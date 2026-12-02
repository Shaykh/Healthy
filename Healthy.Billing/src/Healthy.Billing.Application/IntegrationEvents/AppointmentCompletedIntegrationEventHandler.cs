using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Billing.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>AppointmentCompletedIntegrationEvent</c>, émis par le service Appointment.
/// Crée une facture brouillon pour le patient lorsqu'un rendez-vous est terminé (devise et montant : <see cref="DraftInvoiceOptions"/>).
/// Idempotent : si une facture existe déjà pour ce rendez-vous (quel que soit son statut), la création est ignorée.
/// Échec : <c>Duplicate</c> vaut succès, <c>Validation</c> est définitif (DLQ directe), tout autre code lève une exception ordinaire (retry puis DLQ).
/// </summary>
public sealed class AppointmentCompletedIntegrationEventHandler(
    IInvoiceRepository repository,
    ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>> createInvoiceHandler,
    IOptions<DraftInvoiceOptions> draftOptions,
    ILogger<AppointmentCompletedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentCompletedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentCompletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentCompleted: AppointmentId={AppointmentId}, PatientId={PatientId}; creating draft invoice if needed.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var existingInvoice = await repository.GetByAppointmentIdAsync(integrationEvent.AppointmentId, cancellationToken);
        if (existingInvoice.IsSuccess && existingInvoice.Value is not null)
        {
            logger.LogInformation(
                "Invoice already exists for appointment {AppointmentId}, skipping (idempotent). InvoiceId={InvoiceId}, Status={Status}",
                integrationEvent.AppointmentId,
                existingInvoice.Value.Id,
                existingInvoice.Value.Status);
            return;
        }

        var command = new CreateInvoiceCommand(
            integrationEvent.PatientId,
            InvoiceStatus.Draft,
            Amount: draftOptions.Value.DefaultAmount,
            Currency: draftOptions.Value.Currency,
            IssueDate: null,
            DueDate: null,
            Description: "Appointment completed",
            AppointmentId: integrationEvent.AppointmentId);

        var result = await createInvoiceHandler.HandleAsync(command, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Draft invoice created for completed appointment: InvoiceId={InvoiceId}", result.Value.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Invoice already exists for appointment {AppointmentId}; skipping (idempotent).", integrationEvent.AppointmentId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create draft invoice for appointment {integrationEvent.AppointmentId}");
    }
}
