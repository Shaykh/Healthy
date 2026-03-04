using Healthy.Shared.Application.Common;

namespace Healthy.Billing.Infrastructure.Persistence;

/// <summary>
/// Unit of work that commits the BillingDbContext. Used so command handlers commit
/// after dispatching domain events (and outbox writes) in a single transaction.
/// </summary>
public sealed class BillingUnitOfWork(BillingDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
