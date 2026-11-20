using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Persistence;

namespace Healthy.Billing.Infrastructure.Persistence;

/// <summary>
/// Unit of work that commits the BillingDbContext. Used so command handlers commit
/// after dispatching domain events (and outbox writes) in a single transaction.
/// </summary>
public sealed class BillingUnitOfWork(BillingDbContext context) : IUnitOfWork
{
    /// <summary>
    /// Enregistre les changements ; une violation d'unicité PostgreSQL (<c>23505</c>) est traduite en
    /// <see cref="UniqueConstraintViolationException"/>, les autres exceptions remontent telles quelles (D8).
    /// </summary>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesTranslatingUniqueViolationsAsync(cancellationToken);
}
