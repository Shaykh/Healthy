using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Persistence;

namespace Healthy.Billing.Infrastructure.Persistence;

/// <summary>
/// Unité de travail qui valide le <c>BillingDbContext</c>. Elle permet aux handlers de commande de valider
/// après avoir réparti les événements de domaine (et les écritures dans l'outbox) en une seule transaction.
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
