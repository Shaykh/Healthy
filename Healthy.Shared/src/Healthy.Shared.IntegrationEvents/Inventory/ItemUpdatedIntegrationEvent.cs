namespace Healthy.Shared.IntegrationEvents.Inventory;

/// <summary>
/// Événement d'intégration publié lorsqu'un article d'inventaire est mis à jour.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ItemUpdatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de l'article.</summary>
    public Guid ItemId { get; init; }
    /// <summary>Code de l'article.</summary>
    public string ItemCode { get; init; } = string.Empty;
    /// <summary>Nom de l'article.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Catégorie de l'article.</summary>
    public string Category { get; init; } = string.Empty;
    /// <summary>Quantité en stock, exprimée dans l'unité <c>Unit</c>.</summary>
    public decimal Quantity { get; init; }
    /// <summary>Unité de mesure de la quantité.</summary>
    public string Unit { get; init; } = string.Empty;
}
