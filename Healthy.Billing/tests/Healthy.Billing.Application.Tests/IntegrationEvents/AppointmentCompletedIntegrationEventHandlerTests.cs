using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Tests.IntegrationEvents;

public class AppointmentCompletedIntegrationEventHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly Mock<ICommandHandler<CreateInvoiceCommand, Result<DTOs.InvoiceResponse>>> _createInvoiceHandlerMock;
    private readonly Mock<ILogger<AppointmentCompletedIntegrationEventHandler>> _loggerMock;
    private readonly AppointmentCompletedIntegrationEventHandler _handler;

    public AppointmentCompletedIntegrationEventHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _createInvoiceHandlerMock = new Mock<ICommandHandler<CreateInvoiceCommand, Result<DTOs.InvoiceResponse>>>();
        _loggerMock = new Mock<ILogger<AppointmentCompletedIntegrationEventHandler>>();
        _handler = new AppointmentCompletedIntegrationEventHandler(_repositoryMock.Object, _createInvoiceHandlerMock.Object, Options.Create(new DraftInvoiceOptions()), _loggerMock.Object);
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenNoExistingDraft_ThenSendsCreateInvoiceCommandWithDraftAndCorrectPatientId()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var occurredOn = DateTime.UtcNow.AddMinutes(-1);
        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            OccurredOn = occurredOn
        };

        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)));

        var expectedInvoiceId = Guid.NewGuid();
        _createInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new DTOs.InvoiceResponse
            {
                Id = expectedInvoiceId,
                PatientId = patientId,
                InvoiceNumber = "INV-2025-00001",
                Status = InvoiceStatus.Draft,
                Amount = 0,
                Currency = "XOF",
                IssueDate = DateOnly.FromDateTime(DateTime.UtcNow),
                DueDate = null,
                Description = "Appointment completed",
                AppointmentId = appointmentId
            }));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _createInvoiceHandlerMock.Verify(
            m => m.HandleAsync(
                It.Is<CreateInvoiceCommand>(c =>
                    c.PatientId == patientId &&
                    c.Status == InvoiceStatus.Draft &&
                    c.Amount == 0 &&
                    c.Currency == "XOF" &&
                    c.Description == "Appointment completed" &&
                    c.AppointmentId == appointmentId),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenCreateInvoiceFailsWithValidation_ThenThrowsPermanentFailure()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            OccurredOn = DateTime.UtcNow
        };

        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)));

        _createInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DTOs.InvoiceResponse>(Error.Validation("Validation failed")));

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => _handler.HandleAsync(integrationEvent, CancellationToken.None));

        _createInvoiceHandlerMock.Verify(
            m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(ErrorCategory.NotFound)]
    [InlineData(ErrorCategory.Conflict)]
    [InlineData(ErrorCategory.Internal)]
    public async Task GivenAppointmentCompletedEvent_WhenCreateInvoiceFailsWithTransientCategory_ThenThrowsOrdinaryException(ErrorCategory category)
    {
        var appointmentId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent { AppointmentId = appointmentId, PatientId = Guid.NewGuid(), OccurredOn = DateTime.UtcNow };
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)));
        _createInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DTOs.InvoiceResponse>(new Error("common.transient", "transient failure", category)));

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(integrationEvent, CancellationToken.None));

        exception.ShouldNotBeOfType<PermanentIntegrationEventException>();
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenCreateInvoiceReturnsDuplicate_ThenTreatedAsSuccess()
    {
        var appointmentId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent { AppointmentId = appointmentId, PatientId = Guid.NewGuid(), OccurredOn = DateTime.UtcNow };
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)));
        _createInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DTOs.InvoiceResponse>(Error.Duplicate("An invoice already exists for this appointment.")));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None).ShouldNotThrowAsync();
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenDraftAlreadyExistsForAppointment_ThenDoesNotSendCreateInvoiceCommand()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            OccurredOn = DateTime.UtcNow
        };

        var existingDraft = TestDataBuilder.CreateInvoice(
            patientId: patientId,
            status: InvoiceStatus.Draft,
            appointmentId: appointmentId);

        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(existingDraft));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _createInvoiceHandlerMock.Verify(
            m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenInvoiceAlreadyIssuedForAppointment_ThenDoesNotSendCreateInvoiceCommand()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent { AppointmentId = appointmentId, PatientId = patientId, OccurredOn = DateTime.UtcNow };
        var issued = TestDataBuilder.CreateInvoice(patientId: patientId, status: InvoiceStatus.Issued, appointmentId: appointmentId);
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(issued));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _createInvoiceHandlerMock.Verify(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenCustomDraftInvoiceOptions_WhenNoExistingDraft_ThenCommandUsesConfiguredCurrencyAndAmount()
    {
        var appointmentId = Guid.NewGuid();
        var integrationEvent = new AppointmentCompletedIntegrationEvent { AppointmentId = appointmentId, PatientId = Guid.NewGuid(), OccurredOn = DateTime.UtcNow };
        var handler = new AppointmentCompletedIntegrationEventHandler(
            _repositoryMock.Object,
            _createInvoiceHandlerMock.Object,
            Options.Create(new DraftInvoiceOptions { Currency = "EUR", DefaultAmount = 25.5m }),
            _loggerMock.Object);
        _repositoryMock
            .Setup(r => r.GetByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId)));
        _createInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new DTOs.InvoiceResponse { Id = Guid.NewGuid(), AppointmentId = appointmentId }));

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        _createInvoiceHandlerMock.Verify(
            m => m.HandleAsync(
                It.Is<CreateInvoiceCommand>(c => c.Currency == "EUR" && c.Amount == 25.5m),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
