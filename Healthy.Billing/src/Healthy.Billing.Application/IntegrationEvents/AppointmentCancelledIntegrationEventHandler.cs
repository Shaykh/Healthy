using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Billing.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>AppointmentCancelledIntegrationEvent</c>, émis par le service Appointment.
/// Annule la facture brouillon liée à ce rendez-vous (par <c>AppointmentId</c>), s'il y en a une.
/// </summary>
public sealed class AppointmentCancelledIntegrationEventHandler(
    IInvoiceRepository repository,
    ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>> updateInvoiceHandler,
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
            // NotFound = aucun brouillon à annuler (cas normal) ; tout autre échec de lecture est transitoire et réessayé.
            if (draftResult.IsFailure && draftResult.Error.Category != ErrorCategory.NotFound)
                throw IntegrationEventFailure.ToException(draftResult.Error, $"Failed to look up draft invoice for cancelled appointment {integrationEvent.AppointmentId}");
            return;
        }

        var invoice = draftResult.Value;
        var updateResult = await updateInvoiceHandler.HandleAsync(new UpdateInvoiceCommand(
            invoice.Id,
            InvoiceStatus.Cancelled,
            invoice.Amount,
            invoice.Currency,
            invoice.DueDate,
            invoice.Description), cancellationToken);

        if (updateResult.IsSuccess)
            logger.LogInformation("Cancelled draft invoice {InvoiceId} for cancelled appointment {AppointmentId}", invoice.Id, integrationEvent.AppointmentId);
        else if (IntegrationEventFailure.IsDuplicate(updateResult.Error))
            logger.LogInformation("Draft invoice {InvoiceId} is already cancelled; skipping (idempotent).", invoice.Id);
        else
            throw IntegrationEventFailure.ToException(updateResult.Error, $"Failed to cancel draft invoice {invoice.Id}");
    }
}
