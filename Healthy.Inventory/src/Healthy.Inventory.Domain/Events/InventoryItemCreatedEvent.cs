using Healthy.Shared.Domain.Events;

namespace Healthy.Inventory.Domain.Events;

/// <summary>
/// Domain event raised when an inventory item is created.
/// </summary>
public sealed record InventoryItemCreatedEvent(
    Guid ItemId,
    string ItemCode,
    string Name,
    string Category,
    decimal Quantity,
    string Unit) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
