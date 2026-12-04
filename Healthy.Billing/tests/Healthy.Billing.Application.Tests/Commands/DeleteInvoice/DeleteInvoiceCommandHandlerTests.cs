using Healthy.Billing.Application.Commands.DeleteInvoice;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.Commands.DeleteInvoice;

public class DeleteInvoiceCommandHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly DeleteInvoiceCommandHandler _handler;

    public DeleteInvoiceCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _handler = new DeleteInvoiceCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenExistingInvoice_WhenHandling_ThenDeletesAndReturnsSuccess()
    {
        var invoice = TestDataBuilder.CreateInvoice();
        var command = new DeleteInvoiceCommand(invoice.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(invoice));

        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.DeleteAsync(invoice, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentInvoice_WhenHandling_ThenReturnsNotFound()
    {
        var invoiceId = Guid.NewGuid();
        var command = new DeleteInvoiceCommand(invoiceId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoiceId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", invoiceId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenExistingInvoice_WhenHandling_ThenSaveChangesIsCalled()
    {
        var invoice = TestDataBuilder.CreateInvoice();

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(invoice));
        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(new DeleteInvoiceCommand(invoice.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenRepositoryDeleteFails_WhenHandling_ThenReturnsFailureAndDoesNotSave()
    {
        var invoice = TestDataBuilder.CreateInvoice();
        var failure = Error.Conflict("Delete failed");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(invoice));
        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(failure));

        var result = await _handler.HandleAsync(new DeleteInvoiceCommand(invoice.Id), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(failure.Code);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
