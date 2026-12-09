using Healthy.Shared.Application.Common;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>Unité de travail qui valide le <see cref="DirectoryDbContext"/> (données et outbox dans la même transaction).</summary>
public sealed class DirectoryUnitOfWork(DirectoryDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
