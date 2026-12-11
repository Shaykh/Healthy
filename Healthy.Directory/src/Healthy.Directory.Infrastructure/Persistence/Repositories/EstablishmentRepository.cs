using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Directory.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Healthy.Directory.Infrastructure.Persistence.Repositories;

/// <summary>
/// Dépôt de l'établissement et de ses données. Les lectures passent par le filtre global d'établissement (aligné sur la RLS) ; l'appelant positionne
/// le contexte d'établissement (<c>IAccessGuard</c> pour l'établissement actif, <c>Use</c> pour la cible d'une action d'administration).
/// </summary>
internal sealed class EstablishmentRepository(DirectoryDbContext context) : IEstablishmentRepository
{
    private const int GeographySrid = 4326;

    public Task<Establishment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Establishments.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task AddAsync(Establishment establishment, CancellationToken cancellationToken = default) =>
        await context.Establishments.AddAsync(establishment, cancellationToken);

    public async Task<IReadOnlyList<Site>> GetSitesAsync(Guid establishmentId, CancellationToken cancellationToken = default) =>
        await context.Sites.Where(s => s.EstablishmentId == establishmentId).OrderBy(s => s.CreatedAt).ToListAsync(cancellationToken);

    public async Task AddSiteAsync(Site site, CancellationToken cancellationToken = default)
    {
        await context.Sites.AddAsync(site, cancellationToken);
        if (site.Latitude is { } latitude && site.Longitude is { } longitude)
        {
            // Géographie (x = longitude, y = latitude) ; les colonnes Latitude et Longitude restent la source lisible, la propriété fantôme sert aux requêtes spatiales.
            context.Entry(site).Property<Point?>(SiteConfiguration.LocationProperty).CurrentValue =
                new Point(longitude, latitude) { SRID = GeographySrid };
        }
    }

    public Task<EstablishmentSettings?> GetCurrentSettingsAsync(Guid establishmentId, CancellationToken cancellationToken = default) =>
        context.EstablishmentSettings
            .Where(s => s.EstablishmentId == establishmentId)
            .OrderByDescending(s => s.Version)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddSettingsAsync(EstablishmentSettings settings, CancellationToken cancellationToken = default) =>
        await context.EstablishmentSettings.AddAsync(settings, cancellationToken);

    public async Task<IReadOnlyList<EstablishmentDocument>> GetDocumentsAsync(Guid establishmentId, CancellationToken cancellationToken = default) =>
        await context.EstablishmentDocuments.Where(d => d.EstablishmentId == establishmentId).OrderBy(d => d.CreatedAt).ToListAsync(cancellationToken);

    public async Task<bool> AddDocumentIfAbsentAsync(EstablishmentDocument document, CancellationToken cancellationToken = default)
    {
        if (await context.EstablishmentDocuments.AnyAsync(d => d.Id == document.Id, cancellationToken))
            return false;

        await context.EstablishmentDocuments.AddAsync(document, cancellationToken);
        return true;
    }

    public Task<EstablishmentPractitioner?> GetPractitionerAsync(Guid membershipId, CancellationToken cancellationToken = default) =>
        context.EstablishmentPractitioners.FirstOrDefaultAsync(p => p.Id == membershipId, cancellationToken);

    public async Task AddPractitionerAsync(EstablishmentPractitioner practitioner, CancellationToken cancellationToken = default) =>
        await context.EstablishmentPractitioners.AddAsync(practitioner, cancellationToken);

    public async Task<int> CountVerifiedActivePractitionersAsync(Guid establishmentId, CancellationToken cancellationToken = default)
    {
        // Les rôles sont en JSON : le filtre « praticien actif » se termine en mémoire sur les seules appartenances actives de l'établissement.
        var active = await context.EstablishmentPractitioners
            .Where(p => p.EstablishmentId == establishmentId && p.Status == EstablishmentPractitioner.ActiveStatus && p.ProfessionalId != null)
            .ToListAsync(cancellationToken);
        var professionalIds = active.Where(p => p.IsActivePractitioner).Select(p => p.ProfessionalId!.Value).Distinct().ToList();
        if (professionalIds.Count == 0)
            return 0;

        return await context.ProfessionalStates.CountAsync(
            s => professionalIds.Contains(s.ProfessionalId) && s.Status == ProfessionalState.VerifiedStatus, cancellationToken);
    }
}
