using Healthy.Shared.Domain.Events;

namespace Healthy.Inventory.Domain.Events;

/// <summary>
/// Événement de domaine levé à la mise à jour d'un article de stock.
/// </summary>
public sealed record InventoryItemUpdatedEvent(
    Guid ItemId,
    string ItemCode,
    string Name,
    string Category,
    decimal Quantity,
    string Unit) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
