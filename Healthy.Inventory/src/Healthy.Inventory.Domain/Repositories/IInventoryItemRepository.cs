using Healthy.Shared.Domain.Common;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Domain.Repositories;

/// <summary>
/// Repository interface for inventory item aggregate.
/// </summary>
public interface IInventoryItemRepository
{
    Task<Result<InventoryItemAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<InventoryItemAggregate?>> GetByItemCodeAsync(string itemCode, CancellationToken cancellationToken = default);
    Task<Result<IEnumerable<InventoryItemAggregate>>> GetAsync(
        string? search = null,
        string? category = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);
    Task<Result<int>> GetTotalCountAsync(string? search = null, string? category = null, CancellationToken cancellationToken = default);
    Task<Result<InventoryItemAggregate>> AddAsync(InventoryItemAggregate item, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(InventoryItemAggregate item, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(InventoryItemAggregate item, CancellationToken cancellationToken = default);
    Task<Result<bool>> ExistsByItemCodeAsync(string itemCode, Guid? excludeItemId = null, CancellationToken cancellationToken = default);
}
