using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence.Repositories;

internal sealed class ProfessionalStateRepository(DirectoryDbContext context) : IProfessionalStateRepository
{
    public Task<ProfessionalState?> GetAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        context.ProfessionalStates.FirstOrDefaultAsync(s => s.ProfessionalId == professionalId, cancellationToken);

    public async Task AddAsync(ProfessionalState state, CancellationToken cancellationToken = default) =>
        await context.ProfessionalStates.AddAsync(state, cancellationToken);
}
