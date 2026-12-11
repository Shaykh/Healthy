using Healthy.Shared.Application.Common;

namespace Healthy.Notification.Infrastructure.Persistence;

/// <summary>Unité de travail qui valide le <see cref="NotificationDbContext"/>.</summary>
public sealed class NotificationUnitOfWork(NotificationDbContext context) : IUnitOfWork
{
    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
