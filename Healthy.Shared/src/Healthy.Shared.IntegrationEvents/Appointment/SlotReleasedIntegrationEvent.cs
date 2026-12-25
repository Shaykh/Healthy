namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.slot-released</c>) quand une période réservée est libérée dans la fenêtre d'une inscription active de la liste d'attente, puis pour l'inscrit suivant à
/// l'échéance de l'offre (itération 16, D12, RG-040). Un événement par offre, séquentielle de 30 minutes et non exclusive. Consommé par Notification (SMS d'offre).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record SlotReleasedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant déterministe (UUID v5) du créneau libéré.</summary>
    public Guid SlotId { get; init; }
    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Site.</summary>
    public Guid SiteId { get; init; }
    /// <summary>Acte.</summary>
    public Guid ActId { get; init; }
    /// <summary>Début du créneau (UTC).</summary>
    public DateTime Start { get; init; }
    /// <summary>Offre de la liste d'attente (lien <c>/rendez-vous/offre/{offerId}</c>).</summary>
    public Guid OfferId { get; init; }
    /// <summary>Inscrit auquel le créneau est offert.</summary>
    public Guid WaitlistPatientId { get; init; }
    /// <summary>Patient qui reçoit le SMS : celui qui a inscrit (le responsable pour une personne à charge, RG-039).</summary>
    public Guid RecipientPatientId { get; init; }
    /// <summary>Échéance de l'offre (UTC, 30 minutes).</summary>
    public DateTime ExpiresAt { get; init; }
}
