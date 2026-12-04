using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.Commands.UpdateInvoice;

public class UpdateInvoiceCommandHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateInvoiceCommandHandler _handler;

    public UpdateInvoiceCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new UpdateInvoiceCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenInvoiceIsUpdatedAndReturned()
    {
        var invoice = TestDataBuilder.CreateInvoice();
        var command = new UpdateInvoiceCommand(
            invoice.Id,
            InvoiceStatus.Paid,
            200m,
            "EUR",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)),
            "Paid in full");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(invoice));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Status.ShouldBe(InvoiceStatus.Paid);
        result.Value.Amount.ShouldBe(200m);
        result.Value.Currency.ShouldBe("EUR");
        result.Value.Description.ShouldBe("Paid in full");

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentInvoice_WhenHandling_ThenReturnsNotFound()
    {
        var invoiceId = Guid.NewGuid();
        var command = new UpdateInvoiceCommand(invoiceId, InvoiceStatus.Issued, 100m, "USD", null, null);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoiceId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", invoiceId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
