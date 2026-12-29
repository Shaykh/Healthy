namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.expired</c>) à l'échéance de la retenue sans paiement (itération 17, D4). Consommé par Notification (application seulement).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentExpiredIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé : destinataire des messages (RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
}
