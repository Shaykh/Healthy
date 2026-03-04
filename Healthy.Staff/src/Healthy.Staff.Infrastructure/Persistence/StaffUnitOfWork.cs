using Healthy.Shared.Application.Common;

namespace Healthy.Staff.Infrastructure.Persistence;

/// <summary>
/// Unit of work that commits the StaffDbContext. Used so command handlers commit
/// after dispatching domain events (and outbox writes) in a single transaction.
/// </summary>
public sealed class StaffUnitOfWork(StaffDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
