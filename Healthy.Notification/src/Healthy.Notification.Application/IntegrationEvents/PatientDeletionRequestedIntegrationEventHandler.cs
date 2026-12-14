using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// <c>patient.deletion-requested</c> : envoie un SMS portant la date d'effet et le moyen d'annuler (se reconnecter), au numéro projeté (D8, D10). L'absence du contact
/// (projection en retard) est transitoire : reprise puis file morte.
/// </summary>
public sealed class PatientDeletionRequestedIntegrationEventHandler(
    ISmsDispatcher dispatcher,
    IPatientContactRepository contacts) : IIntegrationEventHandler<PatientDeletionRequestedIntegrationEvent>
{
    public async Task HandleAsync(PatientDeletionRequestedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var contact = await PatientContactProjection.RequireAsync(contacts, integrationEvent.PatientId, cancellationToken);
        if (contact.IsPurged)
            return; // compte déjà supprimé : plus de numéro, rien à envoyer

        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, SmsTemplateCodes.DeletionRequested, integrationEvent.PatientId.ToString(), integrationEvent.PatientId, contact.Phone,
            SmsTemplates.DeletionRequested(integrationEvent.EffectiveAt), cancellationToken);
    }
}
