using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Infrastructure.Persistence.Repositories;

public sealed class InventoryItemRepository(InventoryDbContext context) : IInventoryItemRepository
{
    private readonly InventoryDbContext _context = context;

    public async Task<Result<InventoryItemAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await _context.Items
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

            if (item == null)
                return Result.Failure<InventoryItemAggregate>(Error.NotFound("InventoryItem", id));

            return Result.Success(item);
        }
        catch (Exception ex)
        {
            return Result.Failure<InventoryItemAggregate>(new Error("Internal", $"Error retrieving item: {ex.Message}"));
        }
    }

    public async Task<Result<InventoryItemAggregate?>> GetByItemCodeAsync(string itemCode, CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await _context.Items
                .FirstOrDefaultAsync(i => i.ItemCode == itemCode, cancellationToken);

            return Result.Success<InventoryItemAggregate?>(item);
        }
        catch (Exception ex)
        {
            return Result.Failure<InventoryItemAggregate?>(new Error("Internal", $"Error retrieving item: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<InventoryItemAggregate>>> GetAsync(
        string? search = null,
        string? category = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Items.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(i =>
                    i.Name.ToLower().Contains(term) ||
                    i.ItemCode.ToLower().Contains(term) ||
                    (i.Description != null && i.Description.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim();
                query = query.Where(i => i.Category == cat);
            }

            var items = await query
                .OrderBy(i => i.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<InventoryItemAggregate>>(items);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<InventoryItemAggregate>>(new Error("Internal", $"Error retrieving items: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountAsync(string? search = null, string? category = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Items.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(i =>
                    i.Name.ToLower().Contains(term) ||
                    i.ItemCode.ToLower().Contains(term) ||
                    (i.Description != null && i.Description.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim();
                query = query.Where(i => i.Category == cat);
            }

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting items: {ex.Message}"));
        }
    }

    public async Task<Result<InventoryItemAggregate>> AddAsync(InventoryItemAggregate item, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Items.AddAsync(item, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success(item);
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure<InventoryItemAggregate>(Error.Conflict($"Error adding item: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure<InventoryItemAggregate>(new Error("Internal", $"Error adding item: {ex.Message}"));
        }
    }

    public async Task<Result> UpdateAsync(InventoryItemAggregate item, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Items.Update(item);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            return Result.Failure(Error.Conflict($"Concurrency conflict updating item: {ex.Message}"));
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error updating item: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error updating item: {ex.Message}"));
        }
    }

    public async Task<Result> DeleteAsync(InventoryItemAggregate item, CancellationToken cancellationToken = default)
    {
        try
        {
            item.Delete();
            _context.Items.Update(item);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error deleting item: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error deleting item: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> ExistsByItemCodeAsync(string itemCode, Guid? excludeItemId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Items.Where(i => i.ItemCode == itemCode);
            if (excludeItemId.HasValue)
                query = query.Where(i => i.Id != excludeItemId.Value);

            var exists = await query.AnyAsync(cancellationToken);
            return Result.Success(exists);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking item code: {ex.Message}"));
        }
    }
}
