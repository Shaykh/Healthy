namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.establishment-rejected</c>) au refus motivé d'un établissement (RG-014). Consommé par Notification (administrateurs de l'établissement).
/// L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record EstablishmentRejectedIntegrationEvent : IntegrationEvent
{
    /// <summary>Nom public de l'établissement.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Motif du refus.</summary>
    public string Reason { get; init; } = string.Empty;
    /// <summary>Date (UTC) du refus.</summary>
    public DateTime RejectedAt { get; init; }
}
