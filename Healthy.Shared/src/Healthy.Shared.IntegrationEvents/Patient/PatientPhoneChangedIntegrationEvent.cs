namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié au changement de numéro par le support (US-018). Consommé par Patient (Keycloak) et Notification seule (SMS, <c>patient_contacts</c>). Routing key <c>patient.phone-changed</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientPhoneChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Ancien numéro E.164 (jamais journalisé).</summary>
    public string OldPhone { get; init; } = string.Empty;
    /// <summary>Nouveau numéro E.164 (jamais journalisé).</summary>
    public string NewPhone { get; init; } = string.Empty;
    /// <summary>Date (UTC) du changement.</summary>
    public DateTime ChangedAt { get; init; }
}
