using Healthy.Inventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Infrastructure.Tests.Persistence;

public class InventoryDbContextTests : IDisposable
{
    private readonly InventoryDbContext _context;

    public InventoryDbContextTests()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new InventoryDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public void GivenDbContext_WhenCreated_ThenItemsDbSetIsAvailable()
    {
        _context.Items.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenItem_WhenSaving_ThenItemIsPersisted()
    {
        var item = CreateTestItem();

        _context.Items.Add(item);
        await _context.SaveChangesAsync();

        var saved = await _context.Items.FindAsync(item.Id);
        saved.ShouldNotBeNull();
        saved!.Id.ShouldBe(item.Id);
        saved.ItemCode.ShouldBe(item.ItemCode);
    }

    [Fact]
    public async Task GivenSoftDeletedItem_WhenQuerying_ThenItemIsExcluded()
    {
        var item = CreateTestItem();
        _context.Items.Add(item);
        await _context.SaveChangesAsync();

        item.Delete();
        _context.Items.Update(item);
        await _context.SaveChangesAsync();

        var queryResult = await _context.Items.FirstOrDefaultAsync(i => i.Id == item.Id);
        queryResult.ShouldBeNull();
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenConfigurationIsApplied()
    {
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(InventoryItemAggregate));

        entityType.ShouldNotBeNull();
        entityType!.GetTableName().ShouldBe("InventoryItems");
        entityType.FindPrimaryKey().ShouldNotBeNull();
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenItemCodeIndexIsConfigured()
    {
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(InventoryItemAggregate));

        entityType.ShouldNotBeNull();
        var indexes = entityType!.GetIndexes();
        indexes.ShouldNotBeEmpty();

        var itemCodeIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "ItemCode") && i.IsUnique);
        itemCodeIndex.ShouldNotBeNull();
    }

    private static InventoryItemAggregate CreateTestItem()
    {
        var result = InventoryItemAggregate.Create(
            "MED-001",
            "Bandages",
            null,
            "Supplies",
            100,
            "pieces",
            10);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
