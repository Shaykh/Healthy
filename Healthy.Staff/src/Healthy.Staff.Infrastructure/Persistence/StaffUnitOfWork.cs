using Healthy.Shared.Application.Common;

namespace Healthy.Staff.Infrastructure.Persistence;

/// <summary>
/// Unité de travail qui valide le <c>StaffDbContext</c>. Elle permet aux handlers de commande de valider
/// après avoir réparti les événements de domaine (et les écritures dans l'outbox) en une seule transaction.
/// </summary>
public sealed class StaffUnitOfWork(StaffDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
