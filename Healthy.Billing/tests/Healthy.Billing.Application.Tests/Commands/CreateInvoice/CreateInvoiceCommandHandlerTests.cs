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

        var result = await _handler.HandleAsync(command, CancellationToken.None);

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

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenInvoiceNumberTakenByWinnerForSameAppointment_WhenHandling_ThenReturnsDuplicate()
    {
        // Course : le perdant lit le prochain numéro avant que le gagnant n'enregistre, puis voit ce numéro pris au pré-contrôle.
        // Le gagnant a facturé le même rendez-vous : c'est un doublon, pas un conflit.
        var appointmentId = Guid.NewGuid();
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 0m, "USD", null, null, "Appointment completed", appointmentId);
        var winner = TestDataBuilder.CreateInvoice(status: InvoiceStatus.Draft, appointmentId: appointmentId);
        _repositoryMock
            .SetupSequence(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)))
            .ReturnsAsync(Result.Success(winner));
        _repositoryMock
            .Setup(r => r.GetNextInvoiceNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));
        _repositoryMock
            .Setup(r => r.ExistsByInvoiceNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenGetNextInvoiceNumberFails_WhenHandling_ThenReturnsFailure()
    {
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100m, "USD", null, null, null);

        _repositoryMock
            .Setup(r => r.GetNextInvoiceNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int>(Error.Internal("DB error")));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenDraftWithAppointmentId_WhenDraftAlreadyExistsForAppointment_ThenReturnsDuplicate()
    {
        var patientId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var command = new CreateInvoiceCommand(patientId, InvoiceStatus.Draft, 100m, "USD", null, null, "Appointment", appointmentId);

        var existingDraft = TestDataBuilder.CreateInvoice(patientId: patientId, status: InvoiceStatus.Draft, appointmentId: appointmentId);
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(existingDraft));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
        result.Error.Message.ShouldContain("invoice already exists");
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(InvoiceStatus.Draft)]
    [InlineData(InvoiceStatus.Issued)]
    public async Task GivenInvoiceOfAnyStatusLinkedToAppointment_WhenCreating_ThenReturnsDuplicate(InvoiceStatus existingStatus)
    {
        // D6 : une seule facture par rendez-vous, quel que soit son statut (y compris via l'API).
        var patientId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var command = new CreateInvoiceCommand(patientId, InvoiceStatus.Draft, 100m, "USD", null, null, "Appointment", appointmentId);
        var existing = TestDataBuilder.CreateInvoice(patientId: patientId, status: existingStatus, appointmentId: appointmentId);
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(existing));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<InvoiceAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private void SetupAddAndSaveFailure(Exception saveException)
    {
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", id)));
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
        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(saveException);
    }

    [Theory]
    [InlineData("IX_Invoices_AppointmentId_Unique")]
    public async Task GivenUniqueViolationOnAppointmentIndex_WhenHandling_ThenReturnsDuplicate(string constraintName)
    {
        SetupAddAndSaveFailure(new UniqueConstraintViolationException(constraintName, new InvalidOperationException("23505")));
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 0m, "USD", null, null, "Appointment completed", Guid.NewGuid());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
    }

    [Fact]
    public async Task GivenInvoiceNumberCollisionWhileDraftNowExistsForAppointment_WhenHandling_ThenReturnsDuplicate()
    {
        // Course : le gagnant a créé le brouillon entre le pré-contrôle et l'enregistrement ; PostgreSQL signale d'abord le numéro de facture.
        var appointmentId = Guid.NewGuid();
        SetupAddAndSaveFailure(new UniqueConstraintViolationException("IX_Invoices_InvoiceNumber", new InvalidOperationException("23505")));
        var winner = TestDataBuilder.CreateInvoice(status: InvoiceStatus.Draft, appointmentId: appointmentId);
        _repositoryMock
            .SetupSequence(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)))
            .ReturnsAsync(Result.Success(winner));
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 0m, "USD", null, null, "Appointment completed", appointmentId);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
    }

    [Fact]
    public async Task GivenUniqueViolationOnInvoiceNumber_WhenHandling_ThenReturnsConflictNotDuplicate()
    {
        SetupAddAndSaveFailure(new UniqueConstraintViolationException("IX_Invoices_InvoiceNumber", new InvalidOperationException("23505")));
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100m, "USD", null, null, null);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
    }

    [Fact]
    public async Task GivenOtherSaveFailure_WhenHandling_ThenExceptionIsNotSwallowed()
    {
        SetupAddAndSaveFailure(new InvalidOperationException("connection lost"));
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100m, "USD", null, null, null);

        await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(command, CancellationToken.None));
    }
}
