namespace Healthy.Inventory.Application.DTOs;

/// <summary>
/// Requête de création d'un article de stock.
/// </summary>
public sealed record CreateItemRequest
{
    public string ItemCode { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Category { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
    public decimal MinimumQuantity { get; init; }
}
