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
/// Cancels the draft invoice linked to this appointment (by AppointmentId), if any.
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

        var draftResult = await repository.GetDraftByAppointmentIdAsync(integrationEvent.AppointmentId, cancellationToken);

        if (draftResult.IsFailure || draftResult.Value is null)
        {
            if (draftResult.IsFailure && draftResult.Error.Code != "NotFound")
                logger.LogWarning("Failed to look up draft invoice for cancelled appointment {AppointmentId}: {Error}", integrationEvent.AppointmentId, draftResult.Error);
            return;
        }

        var invoice = draftResult.Value;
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
