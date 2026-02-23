namespace Healthy.Inventory.Application.DTOs;

/// <summary>
/// Response for inventory item information.
/// </summary>
public sealed record ItemResponse
{
    public Guid Id { get; init; }
    public string ItemCode { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Category { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
    public decimal MinimumQuantity { get; init; }
    public bool IsLowStock { get; init; }
}
