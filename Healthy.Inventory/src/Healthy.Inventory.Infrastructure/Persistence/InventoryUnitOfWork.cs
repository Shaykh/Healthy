using Healthy.Shared.Application.Common;

namespace Healthy.Inventory.Infrastructure.Persistence;

public sealed class InventoryUnitOfWork(InventoryDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
