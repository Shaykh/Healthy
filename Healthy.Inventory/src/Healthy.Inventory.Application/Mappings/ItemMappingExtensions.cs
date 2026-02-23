using Healthy.Inventory.Application.DTOs;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Mappings;

public static class ItemMappingExtensions
{
    public static ItemResponse ToResponse(this InventoryItemAggregate item)
    {
        return new ItemResponse
        {
            Id = item.Id,
            ItemCode = item.ItemCode,
            Name = item.Name,
            Description = item.Description,
            Category = item.Category,
            Quantity = item.Quantity,
            Unit = item.Unit,
            MinimumQuantity = item.MinimumQuantity,
            IsLowStock = item.IsLowStock
        };
    }

    public static IEnumerable<ItemResponse> ToResponse(this IEnumerable<InventoryItemAggregate> items)
    {
        return items.Select(ToResponse);
    }
}
