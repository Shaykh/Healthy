namespace Healthy.Inventory.Application.DTOs;

/// <summary>
/// Request for adjusting an inventory item's quantity (restock or consumption).
/// </summary>
public sealed record AdjustItemQuantityRequest
{
    public decimal QuantityDelta { get; init; }
}
