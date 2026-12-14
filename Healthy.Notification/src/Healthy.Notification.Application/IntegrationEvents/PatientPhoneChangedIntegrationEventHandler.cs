using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// <c>patient.phone-changed</c> : envoie un SMS à l'<b>ancien</b> et au <b>nouveau</b> numéro (RG-080, D8) puis met à jour la projection <c>patient_contacts</c>.
/// Les deux numéros viennent de l'événement (le contact peut être absent). Un échec d'envoi laisse l'exception remonter ; au rejeu, le SMS déjà envoyé est ignoré.
/// </summary>
public sealed class PatientPhoneChangedIntegrationEventHandler(
    ISmsDispatcher dispatcher,
    IPatientContactRepository contacts,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<PatientPhoneChangedIntegrationEvent>
{
    public async Task HandleAsync(PatientPhoneChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var patientId = integrationEvent.PatientId;
        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, SmsTemplateCodes.PhoneChangedOld, $"{patientId}:old", patientId, integrationEvent.OldPhone, SmsTemplates.PhoneChangedOld(), cancellationToken);
        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, SmsTemplateCodes.PhoneChangedNew, $"{patientId}:new", patientId, integrationEvent.NewPhone, SmsTemplates.PhoneChangedNew(), cancellationToken);

        if (await PatientContactProjection.ApplyAsync(contacts, patientId, integrationEvent.NewPhone, integrationEvent.ChangedAt, cancellationToken))
            await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
