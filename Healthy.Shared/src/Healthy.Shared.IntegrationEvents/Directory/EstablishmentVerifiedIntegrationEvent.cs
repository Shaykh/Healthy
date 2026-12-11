namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.establishment-verified</c>) à la validation d'un établissement, et de nouveau à la levée d'une suspension (D10). Consommé par
/// Notification (administrateurs de l'établissement). L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record EstablishmentVerifiedIntegrationEvent : IntegrationEvent
{
    /// <summary>Nom public de l'établissement.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Date (UTC) de la vérification.</summary>
    public DateTime VerifiedAt { get; init; }
}
