namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.cancelled.v2</c>) à l'annulation d'un rendez-vous par le patient ou l'établissement (itération 16, D3, D9, D10). Remplace <c>appointment.cancelled</c>
/// de l'ancien modèle : <b>aucun motif</b> (texte libre, classe S, interdit par le catalogue § 6.3). Consommé par Notification et par Payment (remboursement, itération 17).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentCancelledV2IntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé (destinataire des SMS, RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Site.</summary>
    public Guid SiteId { get; init; }
    /// <summary>Début du rendez-vous annulé (UTC).</summary>
    public DateTime Start { get; init; }
    /// <summary>Auteur de l'annulation : <c>patient</c> ou <c>establishment</c>.</summary>
    public string CancelledBy { get; init; } = string.Empty;
    /// <summary>Faux seulement si le patient annule hors délai un rendez-vous payé par acompte (itération 17, D10) ; absent = vrai.</summary>
    public bool RefundEligible { get; init; } = true;
    /// <summary>Faux si le rendez-vous attendait encore son paiement au moment de l'annulation (itération 17) ; absent = vrai.</summary>
    public bool WasConfirmed { get; init; } = true;
}
