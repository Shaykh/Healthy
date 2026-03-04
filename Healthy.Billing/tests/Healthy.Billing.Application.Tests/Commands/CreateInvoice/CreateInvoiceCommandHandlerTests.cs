using Healthy.Billing.Application.Commands.CreateInvoice;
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

namespace Healthy.Billing.Application.Tests.Commands.CreateInvoice;

public class CreateInvoiceCommandHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateInvoiceCommandHandler _handler;

    public CreateInvoiceCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CreateInvoiceCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenInvoiceIsCreatedAndReturned()
    {
        var patientId = Guid.NewGuid();
        var command = new CreateInvoiceCommand(patientId, InvoiceStatus.Draft, 99.99m, "USD", null, null, "Test");

        _repositoryMock
            .Setup(r => r.GetNextInvoiceNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByInvoiceNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((InvoiceAggregate i, CancellationToken _) => Result.Success(i));

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.Amount.ShouldBe(99.99m);
        result.Value.InvoiceNumber.ShouldStartWith("INV-");
    }

    [Fact]
    public async Task GivenInvoiceNumberAlreadyExists_WhenHandling_ThenReturnsConflict()
    {
        var patientId = Guid.NewGuid();
        var command = new CreateInvoiceCommand(patientId, InvoiceStatus.Draft, 100m, "USD", null, null, null);

        _repositoryMock
            .Setup(r => r.GetNextInvoiceNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByInvoiceNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true)); // number already exists

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Conflict");
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenGetNextInvoiceNumberFails_WhenHandling_ThenReturnsFailure()
    {
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100m, "USD", null, null, null);

        _repositoryMock
            .Setup(r => r.GetNextInvoiceNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int>(new Error("Internal", "DB error")));

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Internal");
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenDraftWithAppointmentId_WhenDraftAlreadyExistsForAppointment_ThenReturnsConflict()
    {
        var patientId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var command = new CreateInvoiceCommand(patientId, InvoiceStatus.Draft, 100m, "USD", null, null, "Appointment", appointmentId);

        var existingDraft = TestDataBuilder.CreateInvoice(patientId: patientId, status: InvoiceStatus.Draft, appointmentId: appointmentId);
        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(existingDraft));

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Conflict");
        result.Error.Message.ShouldContain("draft invoice already exists");
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
