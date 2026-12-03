using Healthy.Inventory.Domain.Aggregates;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Inventory.Domain.Tests;

public class InventoryItemTests
{
    [Fact]
    public void Create_WithValidData_ReturnsSuccess()
    {
        var result = InventoryItem.Create(
            "MED-001",
            "Bandages",
            "Sterile bandages",
            "Supplies",
            100,
            "pieces",
            10);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ItemCode.ShouldBe("MED-001");
        result.Value.Name.ShouldBe("Bandages");
        result.Value.Category.ShouldBe("Supplies");
        result.Value.Quantity.ShouldBe(100);
        result.Value.Unit.ShouldBe("pieces");
        result.Value.MinimumQuantity.ShouldBe(10);
        result.Value.IsLowStock.ShouldBeFalse();
    }

    [Fact]
    public void Create_WhenQuantityBelowMinimum_IsLowStockTrue()
    {
        var result = InventoryItem.Create("MED-002", "Gloves", null, "Supplies", 5, "boxes", 10);

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsLowStock.ShouldBeTrue();
    }

    [Fact]
    public void Create_WithEmptyItemCode_ReturnsFailure()
    {
        var result = InventoryItem.Create("", "Name", null, "Category", 0, "pieces", 0);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithNegativeQuantity_ReturnsFailure()
    {
        var result = InventoryItem.Create("MED-003", "Name", null, "Category", -1, "pieces", 0);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithValidData_ReturnsSuccess()
    {
        var createResult = InventoryItem.Create("MED-004", "Syringes", null, "Supplies", 50, "pieces", 5);
        createResult.IsSuccess.ShouldBeTrue();
        var item = createResult.Value;

        var updateResult = item.Update("Syringes 10ml", "Disposable", "Supplies", 60, "pieces", 10);

        updateResult.IsSuccess.ShouldBeTrue();
        item.Name.ShouldBe("Syringes 10ml");
        item.Quantity.ShouldBe(60);
    }

    [Fact]
    public void AdjustQuantity_WithPositiveDelta_IncreasesQuantity()
    {
        var createResult = InventoryItem.Create("MED-005", "Masks", null, "Supplies", 20, "pieces", 5);
        createResult.IsSuccess.ShouldBeTrue();
        var item = createResult.Value;

        var adjustResult = item.AdjustQuantity(30);

        adjustResult.IsSuccess.ShouldBeTrue();
        item.Quantity.ShouldBe(50);
    }

    [Fact]
    public void AdjustQuantity_WithNegativeDeltaThatWouldGoNegative_ReturnsFailure()
    {
        var createResult = InventoryItem.Create("MED-006", "Test", null, "Supplies", 10, "pieces", 0);
        createResult.IsSuccess.ShouldBeTrue();
        var item = createResult.Value;

        var adjustResult = item.AdjustQuantity(-20);

        adjustResult.IsFailure.ShouldBeTrue();
        item.Quantity.ShouldBe(10);
    }
}
