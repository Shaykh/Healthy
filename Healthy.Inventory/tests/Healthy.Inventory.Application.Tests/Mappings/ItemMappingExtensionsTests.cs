using Healthy.Inventory.Application.Mappings;
using Healthy.Inventory.Application.Tests.Helpers;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Mappings;

public class ItemMappingExtensionsTests
{
    [Fact]
    public void ToResponse_MapsAllProperties()
    {
        var item = TestDataBuilder.CreateItem(
            itemCode: "MED-001",
            name: "Bandages",
            description: "Sterile",
            category: "Supplies",
            quantity: 100,
            unit: "pieces",
            minimumQuantity: 10);

        var response = item.ToResponse();

        response.Id.ShouldBe(item.Id);
        response.ItemCode.ShouldBe("MED-001");
        response.Name.ShouldBe("Bandages");
        response.Description.ShouldBe("Sterile");
        response.Category.ShouldBe("Supplies");
        response.Quantity.ShouldBe(100);
        response.Unit.ShouldBe("pieces");
        response.MinimumQuantity.ShouldBe(10);
        response.IsLowStock.ShouldBeFalse();
    }
}
