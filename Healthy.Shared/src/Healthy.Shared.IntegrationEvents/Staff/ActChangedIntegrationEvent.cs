namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.act-changed</c>) à la création, la modification ou la suppression d'un acte (RG-018). Consommé par Directory (tarifs, CMU) et Appointment (durées).
/// L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ActChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de l'acte.</summary>
    public Guid ActId { get; init; }
    /// <summary>Identifiant du professionnel porteur de l'acte.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Libellé de l'acte.</summary>
    public string Label { get; init; } = string.Empty;
    /// <summary>Durée en minutes.</summary>
    public int DurationMinutes { get; init; }
    /// <summary>Tarif en francs CFA.</summary>
    public int FeeXof { get; init; }
    /// <summary>Acompte en francs CFA.</summary>
    public int DepositXof { get; init; }
    /// <summary>Acte pris en charge par la CMU.</summary>
    public bool CmuCovered { get; init; }
    /// <summary>Réservation en ligne autorisée.</summary>
    public bool OnlineBooking { get; init; }
    /// <summary>Indique que l'acte est supprimé.</summary>
    public bool Deleted { get; init; }
}
