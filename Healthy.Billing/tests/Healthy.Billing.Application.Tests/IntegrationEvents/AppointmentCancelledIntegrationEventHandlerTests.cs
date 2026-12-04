using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Billing.Application.Mappings;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.IntegrationEvents;

public class AppointmentCancelledIntegrationEventHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly Mock<ICommandHandler<UpdateInvoiceCommand, Result<DTOs.InvoiceResponse>>> _updateInvoiceHandlerMock;
    private readonly Mock<ILogger<AppointmentCancelledIntegrationEventHandler>> _loggerMock;
    private readonly AppointmentCancelledIntegrationEventHandler _handler;

    public AppointmentCancelledIntegrationEventHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _updateInvoiceHandlerMock = new Mock<ICommandHandler<UpdateInvoiceCommand, Result<DTOs.InvoiceResponse>>>();
        _loggerMock = new Mock<ILogger<AppointmentCancelledIntegrationEventHandler>>();
        _handler = new AppointmentCancelledIntegrationEventHandler(
            _repositoryMock.Object,
            _updateInvoiceHandlerMock.Object,
            _loggerMock.Object);
    }

    [Fact]
    public async Task GivenNoDraftInvoiceForAppointment_WhenHandlingAppointmentCancelled_ThenDoesNotSendUpdateInvoice()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCancelledIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            Reason = "Patient requested",
            OccurredOn = DateTime.UtcNow
        };

        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Invoice>(Error.NotFound("Invoice", appointmentId)));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _updateInvoiceHandlerMock.Verify(
            m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenDraftInvoiceLinkedToAppointment_WhenHandlingAppointmentCancelled_ThenSendsUpdateInvoiceWithCancelled()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCancelledIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            Reason = "Cancelled",
            OccurredOn = DateTime.UtcNow
        };

        var draftInvoice = TestDataBuilder.CreateInvoice(
            patientId: patientId,
            status: InvoiceStatus.Draft,
            description: "Appointment completed",
            appointmentId: appointmentId);

        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(draftInvoice));

        _updateInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(draftInvoice.ToResponse()));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _updateInvoiceHandlerMock.Verify(
            m => m.HandleAsync(
                It.Is<UpdateInvoiceCommand>(c =>
                    c.InvoiceId == draftInvoice.Id &&
                    c.Status == InvoiceStatus.Cancelled),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenDraftInvoiceNotLinkedToAppointment_WhenHandlingAppointmentCancelled_ThenDoesNotSendUpdateInvoice()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCancelledIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            Reason = "Cancelled",
            OccurredOn = DateTime.UtcNow
        };

        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Invoice>(Error.NotFound("Invoice", appointmentId)));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _updateInvoiceHandlerMock.Verify(
            m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenGetDraftByAppointmentIdFails_WhenHandlingAppointmentCancelled_ThenDoesNotSendUpdateInvoice()
    {
        var appointmentId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var integrationEvent = new AppointmentCancelledIntegrationEvent
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            Reason = "Cancelled",
            OccurredOn = DateTime.UtcNow
        };

        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Invoice>(Error.NotFound("Db", "error")));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _updateInvoiceHandlerMock.Verify(
            m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenDraftLookupFailsWithNotFoundCategoryAndSpecificCode_WhenHandlingAppointmentCancelled_ThenNothingToCancel()
    {
        var appointmentId = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Invoice>(Error.NotFound("billing.draft_not_found", "Invoice", appointmentId)));

        await _handler.HandleAsync(NewEvent(appointmentId), CancellationToken.None).ShouldNotThrowAsync();

        _updateInvoiceHandlerMock.Verify(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenDraftLookupFailsWithNonNotFoundCategoryButNotFoundLikeCode_WhenHandlingAppointmentCancelled_ThenThrows()
    {
        var appointmentId = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Invoice>(new Error("invoice.not_found", "db down", ErrorCategory.Internal)));

        await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(NewEvent(appointmentId), CancellationToken.None));
    }

    private static AppointmentCancelledIntegrationEvent NewEvent(Guid appointmentId) => new()
    {
        AppointmentId = appointmentId,
        PatientId = Guid.NewGuid(),
        Reason = "Cancelled",
        OccurredOn = DateTime.UtcNow
    };

    [Fact]
    public async Task GivenDraftLookupFailsWithInternalError_WhenHandlingAppointmentCancelled_ThenThrowsSoTheMessageIsRetried()
    {
        var appointmentId = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Domain.Aggregates.Invoice>(Error.Internal("db down")));

        await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(NewEvent(appointmentId), CancellationToken.None));

        _updateInvoiceHandlerMock.Verify(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenUpdateInvoiceFailsWithValidation_WhenHandlingAppointmentCancelled_ThenThrowsPermanentFailure()
    {
        var appointmentId = Guid.NewGuid();
        var draft = TestDataBuilder.CreateInvoice(status: InvoiceStatus.Draft, appointmentId: appointmentId);
        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(draft));
        _updateInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DTOs.InvoiceResponse>(Error.Validation("invalid")));

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => _handler.HandleAsync(NewEvent(appointmentId), CancellationToken.None));
    }

    [Theory]
    [InlineData(ErrorCategory.NotFound)]
    [InlineData(ErrorCategory.Conflict)]
    [InlineData(ErrorCategory.InvalidOperation)]
    public async Task GivenUpdateInvoiceFailsWithTransientCategory_WhenHandlingAppointmentCancelled_ThenThrowsOrdinaryException(ErrorCategory category)
    {
        var appointmentId = Guid.NewGuid();
        var draft = TestDataBuilder.CreateInvoice(status: InvoiceStatus.Draft, appointmentId: appointmentId);
        _repositoryMock
            .Setup(r => r.GetDraftByAppointmentIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(draft));
        _updateInvoiceHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<DTOs.InvoiceResponse>(new Error("common.transient", "transient", category)));

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(NewEvent(appointmentId), CancellationToken.None));

        exception.ShouldNotBeOfType<PermanentIntegrationEventException>();
    }
}
