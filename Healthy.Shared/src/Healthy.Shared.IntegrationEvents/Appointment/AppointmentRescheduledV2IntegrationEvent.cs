namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.rescheduled.v2</c>) au déplacement d'un rendez-vous (itération 16, D3, RG-037). Remplace <c>appointment.rescheduled</c> de l'ancien modèle.
/// <see cref="ProfessionalId"/> et <see cref="SiteId"/> sont ceux du <b>nouveau</b> créneau. Consommé par Notification (rappels replanifiés).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentRescheduledV2IntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous (inchangé par le déplacement).</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé (destinataire des SMS, RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Praticien du nouveau créneau.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Site du nouveau créneau.</summary>
    public Guid SiteId { get; init; }
    /// <summary>Ancien début (UTC).</summary>
    public DateTime OldStart { get; init; }
    /// <summary>Nouveau début (UTC).</summary>
    public DateTime NewStart { get; init; }
}
