using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// <c>patient.account-deleted</c> : envoie le SMS de confirmation <b>avant</b> la purge du contact, puis purge la ligne de <c>patient_contacts</c> (D8, D10) : numéro effacé, ligne conservée comme pierre tombale pour qu'un <c>registered</c> ou un <c>phone-changed</c> tardif ne la recrée pas. Rejeu
/// après purge : si le SMS a déjà été envoyé, rien à faire ; sinon (contact absent, SMS jamais envoyé), l'échec est repris puis placé en file morte.
/// Les notifications de l'application, les préférences et les envois en attente adressés à ce patient (comme responsable aussi) sont supprimés dans la même écriture que le contact,
/// sous la portée RLS du patient.
/// </summary>
public sealed class PatientAccountDeletedIntegrationEventHandler(
    ISmsDispatcher dispatcher,
    IPatientContactRepository contacts,
    IScheduledNotificationRepository scheduled,
    IAppNotificationRepository applicationNotifications,
    INotificationPreferenceRepository preferences,
    IEstablishmentContextAccessor contextAccessor,
    IUnitOfWork unitOfWork,
    ILogger<PatientAccountDeletedIntegrationEventHandler> logger) : IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>
{
    public async Task HandleAsync(PatientAccountDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var recipient = integrationEvent.PatientId.ToString();
        using var patientScope = contextAccessor.Use(null, integrationEvent.PatientId);
        var contact = await contacts.GetAsync(integrationEvent.PatientId, cancellationToken);
        if (contact is null || contact.IsPurged)
        {
            if (await dispatcher.WasSentAsync(integrationEvent.EventId, SmsTemplateCodes.AccountDeleted, recipient, cancellationToken))
            {
                // Reliquat créé après la purge (événement tardif) : supprimé aussi au rejeu.
                if (await RemovePatientDataAsync(integrationEvent.PatientId, cancellationToken) > 0)
                    await unitOfWork.SaveChangesAsync(cancellationToken);

                logger.LogInformation("Contact of patient {PatientId} already purged; nothing to do (idempotent).", integrationEvent.PatientId);
                return;
            }

            throw new InvalidOperationException($"No contact projected for patient {integrationEvent.PatientId}.");
        }

        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, SmsTemplateCodes.AccountDeleted, recipient, integrationEvent.PatientId, contact.Phone, SmsTemplates.AccountDeleted(), cancellationToken);

        await RemovePatientDataAsync(integrationEvent.PatientId, cancellationToken);
        contact.Purge();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Contact of patient {PatientId} purged.", integrationEvent.PatientId);
    }

    private async Task<int> RemovePatientDataAsync(Guid patientId, CancellationToken cancellationToken) =>
        await applicationNotifications.RemoveAllForPatientAsync(patientId, cancellationToken)
        + await preferences.RemoveForPatientAsync(patientId, cancellationToken)
        + await scheduled.RemovePendingForRecipientAsync(patientId, cancellationToken);
}
