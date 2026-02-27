using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Billing.Application.IntegrationEvents;

/// <summary>
/// Handles AppointmentCancelledIntegrationEvent from the Appointment service.
/// Cancels any draft invoice that was created for this appointment (matched by description).
/// </summary>
public sealed class AppointmentCancelledIntegrationEventHandler(
    IInvoiceRepository repository,
    IMediator mediator,
    ILogger<AppointmentCancelledIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentCancelledIntegrationEvent>
{
    public async Task HandleAsync(AppointmentCancelledIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentCancelled: AppointmentId={AppointmentId}, PatientId={PatientId}; cancelling draft invoice if any.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var draftsResult = await repository.GetAsync(
            patientId: integrationEvent.PatientId,
            status: InvoiceStatus.Draft,
            page: 1,
            pageSize: 100,
            cancellationToken);

        if (draftsResult.IsFailure || draftsResult.Value is null)
            return;

        // Match draft invoices created from appointment.completed (description contains appointment id in "N" format)
        var appointmentIdString = integrationEvent.AppointmentId.ToString("N");
        foreach (var invoice in draftsResult.Value)
        {
            if (invoice.Description is null || !invoice.Description.Contains(appointmentIdString, StringComparison.Ordinal))
                continue;

            var updateResult = await mediator.Send(new UpdateInvoiceCommand(
                invoice.Id,
                InvoiceStatus.Cancelled,
                invoice.Amount,
                invoice.Currency,
                invoice.DueDate,
                invoice.Description), cancellationToken);

            if (updateResult.IsSuccess)
                logger.LogInformation("Cancelled draft invoice {InvoiceId} for cancelled appointment {AppointmentId}", invoice.Id, integrationEvent.AppointmentId);
            else
                logger.LogWarning("Failed to cancel draft invoice {InvoiceId}: {Error}", invoice.Id, updateResult.Error);
        }
    }
}
