using Healthy.Inventory.Domain.Aggregates;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Helpers;

public static class TestDataBuilder
{
    public static InventoryItem CreateItem(
        string itemCode = "TEST-001",
        string name = "Test Item",
        string? description = null,
        string category = "Supplies",
        decimal quantity = 100,
        string unit = "pieces",
        decimal minimumQuantity = 10)
    {
        var result = InventoryItem.Create(itemCode, name, description, category, quantity, unit, minimumQuantity);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
