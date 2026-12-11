using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Staff.Infrastructure.Persistence.Repositories;

/// <summary>Dépôt EF Core des actes (filtrés par l'établissement actif et la RLS).</summary>
public sealed class ActRepository(StaffDbContext context) : IActRepository
{
    public Task<Act?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Acts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Act>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.Acts.AsNoTracking().OrderBy(a => a.Label).ToListAsync(cancellationToken);

    public async Task AddAsync(Act act, CancellationToken cancellationToken = default) =>
        await context.Acts.AddAsync(act, cancellationToken);
}
