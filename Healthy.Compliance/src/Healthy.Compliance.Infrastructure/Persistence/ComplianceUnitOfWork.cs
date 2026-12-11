using Healthy.Shared.Application.Common;

namespace Healthy.Compliance.Infrastructure.Persistence;

/// <summary>Unité de travail qui valide le <see cref="ComplianceDbContext"/> : métier et outbox dans une même transaction.</summary>
public sealed class ComplianceUnitOfWork(ComplianceDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
