using Healthy.Notification.Domain.Entities;

namespace Healthy.Notification.Domain.Repositories;

/// <summary>Projection des téléphones des patients (<c>patient_contacts</c>, D8) et journal des SMS envoyés (<c>sms_log</c>).</summary>
public interface IPatientContactRepository
{
    /// <summary>Lit le contact d'un patient.</summary>
    Task<PatientContact?> GetAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un contact.</summary>
    Task AddAsync(PatientContact contact, CancellationToken cancellationToken = default);

    /// <summary>Supprime un contact (purge à <c>patient.account-deleted</c>).</summary>
    void Remove(PatientContact contact);

    /// <summary>Indique si le SMS identifié par <paramref name="sourceEventId"/>, <paramref name="template"/> et <paramref name="recipient"/> a déjà été envoyé.</summary>
    Task<bool> SmsExistsAsync(Guid sourceEventId, string template, string recipient, CancellationToken cancellationToken = default);

    /// <summary>Enregistre un SMS envoyé.</summary>
    Task AddSmsAsync(SmsLog log, CancellationToken cancellationToken = default);
}
