namespace Healthy.Inventory.Application.DTOs;

/// <summary>
/// Paginated list of inventory items.
/// </summary>
public sealed record ItemListResponse
{
    public IReadOnlyList<ItemResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
