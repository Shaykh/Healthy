using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence.Repositories;

internal sealed class ReferentialRepository(DirectoryDbContext context) : IReferentialRepository
{
    public async Task<IReadOnlyList<ReferentialEntry>> ListAsync(string kind, bool includeInactive, CancellationToken cancellationToken = default) =>
        await context.ReferentialEntries
            .Where(r => r.Kind == kind && (includeInactive || r.Active))
            .OrderBy(r => r.Label)
            .ToListAsync(cancellationToken);

    public Task<ReferentialEntry?> GetAsync(string kind, string code, CancellationToken cancellationToken = default) =>
        context.ReferentialEntries.FirstOrDefaultAsync(r => r.Kind == kind && r.Code == code, cancellationToken);

    public async Task AddAsync(ReferentialEntry entry, CancellationToken cancellationToken = default) =>
        await context.ReferentialEntries.AddAsync(entry, cancellationToken);
}
