using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Domain;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Billing.Application.IntegrationEvents;

/// <summary>
/// Handles AppointmentCompletedIntegrationEvent from the Appointment service.
/// Creates a draft invoice for the patient when an appointment is completed.
/// </summary>
public sealed class AppointmentCompletedIntegrationEventHandler(
    IMediator mediator,
    ILogger<AppointmentCompletedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentCompletedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentCompletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentCompleted: AppointmentId={AppointmentId}, PatientId={PatientId}; creating draft invoice.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var command = new CreateInvoiceCommand(
            integrationEvent.PatientId,
            InvoiceStatus.Draft,
            Amount: 0,
            Currency: "USD",
            IssueDate: null,
            DueDate: null,
            Description: $"Appointment completed ({integrationEvent.AppointmentId:N})");

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Draft invoice created for completed appointment: InvoiceId={InvoiceId}", result.Value.Id);
        else
            logger.LogWarning("Failed to create draft invoice for appointment {AppointmentId}: {Error}", integrationEvent.AppointmentId, result.Error);
    }
}
