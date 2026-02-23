using Healthy.Inventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Infrastructure.Tests.Persistence.Configurations;

public class InventoryItemConfigurationTests
{
    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenTableNameIsSet()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new InventoryDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(InventoryItemAggregate));

        entityType.ShouldNotBeNull();
        entityType!.GetTableName().ShouldBe("InventoryItems");
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenQueryFilterIsApplied()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new InventoryDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(InventoryItemAggregate));

        entityType.ShouldNotBeNull();
        var queryFilters = entityType!.GetDeclaredQueryFilters();
        queryFilters.ShouldNotBeEmpty();
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenItemCodeIndexIsUnique()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new InventoryDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(InventoryItemAggregate));

        entityType.ShouldNotBeNull();
        var indexes = entityType!.GetIndexes().ToList();
        var itemCodeIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "ItemCode") && i.IsUnique);
        itemCodeIndex.ShouldNotBeNull();
        itemCodeIndex!.GetDatabaseName().ShouldBe("IX_InventoryItems_ItemCode");
    }
}
