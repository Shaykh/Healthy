using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>Projection du téléphone d'un patient (<c>patient_contacts</c>) et résolution pour les SMS qui lui sont destinés.</summary>
internal static class PatientContactProjection
{
    /// <summary>
    /// Crée ou met à jour le contact (écriture non validée). Retourne <see langword="false"/> si l'événement est plus ancien que l'état courant ou si le contact est
    /// purgé (pierre tombale : jamais recréé).
    /// </summary>
    public static async Task<bool> ApplyAsync(IPatientContactRepository contacts, Guid patientId, string phone, DateTime occurredAt, CancellationToken cancellationToken)
    {
        var existing = await contacts.GetAsync(patientId, cancellationToken);
        if (existing is null)
        {
            await contacts.AddAsync(PatientContact.Create(patientId, phone, occurredAt), cancellationToken);
            return true;
        }

        return existing.Apply(phone, occurredAt);
    }

    /// <summary>Indique si le contact du patient est purgé (compte supprimé) : tout événement de contact reçu ensuite est ignoré.</summary>
    public static async Task<bool> IsPurgedAsync(IPatientContactRepository contacts, Guid patientId, CancellationToken cancellationToken) =>
        (await contacts.GetAsync(patientId, cancellationToken))?.IsPurged == true;

    /// <summary>
    /// Lit le contact ; son absence est transitoire (<c>patient.registered</c> peut arriver plus tard) : l'exception provoque une reprise puis la file morte.
    /// </summary>
    public static async Task<PatientContact> RequireAsync(IPatientContactRepository contacts, Guid patientId, CancellationToken cancellationToken) =>
        await contacts.GetAsync(patientId, cancellationToken)
        ?? throw new InvalidOperationException($"No contact projected yet for patient {patientId}.");
}
