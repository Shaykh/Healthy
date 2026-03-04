using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Billing.Application.Mappings;
using Healthy.Billing.Application.Tests.Helpers;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Healthy.Billing.Application.Tests.IntegrationEvents;

public class AppointmentCancelledIntegrationEventHandlerTests
{
    private readonly Mock<IInvoiceRepository> _repositoryMock;
    private readonly Mock<IMediator> _mediatorMock;
    private readonly Mock<ILogger<AppointmentCancelledIntegrationEventHandler>> _loggerMock;
    private readonly AppointmentCancelledIntegrationEventHandler _handler;

    public AppointmentCancelledIntegrationEventHandlerTests()
    {
        _repositoryMock = new Mock<IInvoiceRepository>();
        _mediatorMock = new Mock<IMediator>();
        _loggerMock = new Mock<ILogger<AppointmentCancelledIntegrationEventHandler>>();
        _handler = new AppointmentCancelledIntegrationEventHandler(
            _repositoryMock.Object,
            _mediatorMock.Object,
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

        _mediatorMock.Verify(
            m => m.Send(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()),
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

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(draftInvoice.ToResponse()));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _mediatorMock.Verify(
            m => m.Send(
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

        _mediatorMock.Verify(
            m => m.Send(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()),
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

        _mediatorMock.Verify(
            m => m.Send(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
