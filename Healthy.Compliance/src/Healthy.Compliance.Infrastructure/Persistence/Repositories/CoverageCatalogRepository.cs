using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Compliance.Infrastructure.Persistence.Repositories;

/// <summary>Versions du catalogue CMU en ajout seul ; la version en vigueur est la plus récemment importée.</summary>
public sealed class CoverageCatalogRepository(ComplianceDbContext context) : ICoverageCatalogRepository
{
    public Task<CoverageCatalogVersion?> GetCurrentAsync(CancellationToken cancellationToken = default) =>
        context.CoverageCatalogVersions.AsNoTracking().OrderByDescending(v => v.ImportedAt).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<CoverageCatalogVersion>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.CoverageCatalogVersions.AsNoTracking().OrderByDescending(v => v.ImportedAt).ToListAsync(cancellationToken);

    public async Task AddAsync(CoverageCatalogVersion version, CancellationToken cancellationToken = default) =>
        await context.CoverageCatalogVersions.AddAsync(version, cancellationToken);
}
