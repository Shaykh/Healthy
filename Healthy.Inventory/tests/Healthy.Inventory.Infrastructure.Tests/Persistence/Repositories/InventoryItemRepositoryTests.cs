using Healthy.Inventory.Infrastructure.Persistence;
using Healthy.Inventory.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Infrastructure.Tests.Persistence.Repositories;

public class InventoryItemRepositoryTests : IDisposable
{
    private readonly InventoryDbContext _context;
    private readonly InventoryItemRepository _repository;

    public InventoryItemRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new InventoryDbContext(options);
        _repository = new InventoryItemRepository(_context);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenExistingItem_WhenGettingById_ThenReturnsItem()
    {
        var item = CreateTestItem("MED-001");
        await _context.Items.AddAsync(item);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByIdAsync(item.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(item.Id);
        result.Value.ItemCode.ShouldBe("MED-001");
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFoundError()
    {
        var result = await _repository.GetByIdAsync(Guid.NewGuid());

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenItemWithCode_WhenGettingByItemCode_ThenReturnsItem()
    {
        var item = CreateTestItem("MED-042");
        await _context.Items.AddAsync(item);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByItemCodeAsync("MED-042");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value!.Id.ShouldBe(item.Id);
    }

    [Fact]
    public async Task GivenNoItemWithCode_WhenGettingByItemCode_ThenReturnsNull()
    {
        var result = await _repository.GetByItemCodeAsync("MED-999");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeNull();
    }

    [Fact]
    public async Task GivenItems_WhenGettingWithPagination_ThenReturnsPage()
    {
        var i1 = CreateTestItem("MED-001", "Bandages");
        var i2 = CreateTestItem("MED-002", "Gloves");
        var i3 = CreateTestItem("MED-003", "Syringes");
        await _context.Items.AddRangeAsync(i1, i2, i3);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(null, null, page: 1, pageSize: 2);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GivenItems_WhenGettingWithCategory_ThenReturnsMatching()
    {
        var i1 = CreateTestItem("MED-001", "Bandages", "Supplies");
        var i2 = CreateTestItem("MED-002", "Stethoscope", "Equipment");
        await _context.Items.AddRangeAsync(i1, i2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(null, "Supplies", 1, 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldContain(x => x.Category == "Supplies");
        result.Value.ShouldNotContain(x => x.Category == "Equipment");
    }

    [Fact]
    public async Task GivenItem_WhenAdding_ThenItemIsPersisted()
    {
        var item = CreateTestItem("MED-099");

        var result = await _repository.AddAsync(item);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(item);
        var saved = await _context.Items.FindAsync(item.Id);
        saved.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingItem_WhenUpdating_ThenItemIsUpdated()
    {
        var item = CreateTestItem("MED-001", "Bandages");
        await _context.Items.AddAsync(item);
        await _context.SaveChangesAsync();

        item.Update("Bandages Premium", "Sterile", "Supplies", 150, "pieces", 15);
        var result = await _repository.UpdateAsync(item);
        await _context.SaveChangesAsync();

        result.IsSuccess.ShouldBeTrue();
        _context.ChangeTracker.Clear();
        var updated = await _context.Items.FindAsync(item.Id);
        updated.ShouldNotBeNull();
        updated!.Name.ShouldBe("Bandages Premium");
        updated.Quantity.ShouldBe(150);
    }

    [Fact]
    public async Task GivenExistingItem_WhenDeleting_ThenItemIsSoftDeleted()
    {
        var item = CreateTestItem("MED-001");
        await _context.Items.AddAsync(item);
        await _context.SaveChangesAsync();

        var result = await _repository.DeleteAsync(item);
        await _context.SaveChangesAsync();

        result.IsSuccess.ShouldBeTrue();
        var deleted = await _context.Items.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.Id == item.Id);
        deleted.ShouldNotBeNull();
        deleted!.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingItemCode_WhenCheckingExists_ThenReturnsTrue()
    {
        var item = CreateTestItem("MED-001");
        await _context.Items.AddAsync(item);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsByItemCodeAsync("MED-001");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenExcludeItemId_WhenCheckingExists_ThenExcludesThatItem()
    {
        var item = CreateTestItem("MED-001");
        await _context.Items.AddAsync(item);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsByItemCodeAsync("MED-001", excludeItemId: item.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
    }

    private static InventoryItemAggregate CreateTestItem(
        string itemCode = "MED-001",
        string name = "Test Item",
        string category = "Supplies")
    {
        var result = InventoryItemAggregate.Create(
            itemCode,
            name,
            null,
            category,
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
