namespace Healthy.Shared.IntegrationEvents.Inventory;

/// <summary>
/// Integration event published when an inventory item is updated.
/// </summary>
public sealed record ItemUpdatedIntegrationEvent : IntegrationEvent
{
    public Guid ItemId { get; init; }
    public string ItemCode { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
}
