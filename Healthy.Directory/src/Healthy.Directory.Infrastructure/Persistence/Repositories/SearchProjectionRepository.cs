using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence.Repositories;

/// <summary>
/// Dépôt des projections publiques de la recherche (profils, actes, disponibilités, catalogue CMU). Ces tables sont publiques et hors RLS : aucune lecture ne dépend du
/// contexte d'établissement.
/// </summary>
internal sealed class SearchProjectionRepository(DirectoryDbContext context) : ISearchProjectionRepository
{
    public Task<PractitionerProfile?> GetProfileAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        context.PractitionerProfiles.FirstOrDefaultAsync(p => p.ProfessionalId == professionalId, cancellationToken);

    public async Task AddProfileAsync(PractitionerProfile profile, CancellationToken cancellationToken = default) =>
        await context.PractitionerProfiles.AddAsync(profile, cancellationToken);

    public Task<PublicAct?> GetActAsync(Guid actId, CancellationToken cancellationToken = default) =>
        context.PublicActs.FirstOrDefaultAsync(a => a.ActId == actId, cancellationToken);

    public async Task AddActAsync(PublicAct act, CancellationToken cancellationToken = default) =>
        await context.PublicActs.AddAsync(act, cancellationToken);

    public Task<PractitionerAvailability?> GetAvailabilityAsync(Guid professionalId, Guid siteId, CancellationToken cancellationToken = default) =>
        context.PractitionerAvailabilities.FirstOrDefaultAsync(a => a.ProfessionalId == professionalId && a.SiteId == siteId, cancellationToken);

    public async Task AddAvailabilityAsync(PractitionerAvailability availability, CancellationToken cancellationToken = default) =>
        await context.PractitionerAvailabilities.AddAsync(availability, cancellationToken);

    public Task<CoverageCatalogState?> GetCoverageStateAsync(CancellationToken cancellationToken = default) =>
        context.CoverageCatalogStates.FirstOrDefaultAsync(cancellationToken);

    public async Task AddCoverageStateAsync(CoverageCatalogState state, CancellationToken cancellationToken = default) =>
        await context.CoverageCatalogStates.AddAsync(state, cancellationToken);

    public async Task<IReadOnlyCollection<Guid>> GetEstablishmentsAcceptingCmuAsync(CancellationToken cancellationToken = default) =>
        await context.SearchEntries.AsNoTracking().Where(e => e.AcceptsCmu).Select(e => e.EstablishmentId).Distinct().ToListAsync(cancellationToken);
}
