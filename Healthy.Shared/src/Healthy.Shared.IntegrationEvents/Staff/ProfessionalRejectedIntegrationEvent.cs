namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-rejected</c>) au refus d'un profil (RG-014). Consommé par Notification (e-mail avec le motif).
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ProfessionalRejectedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Motif du refus.</summary>
    public string Reason { get; init; } = string.Empty;
    /// <summary>Date (UTC) du refus.</summary>
    public DateTime RejectedAt { get; init; }
}
