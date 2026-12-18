using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>
/// Recalcul de la projection de recherche par clé (D3) : lit l'état d'un établissement (dans la portée de cet établissement, RLS) et des projections transverses, calcule les
/// lignes par <see cref="SearchProjectionBuilder"/>, les compare aux lignes existantes (mise à jour en place, ajout, retrait) et publie
/// <c>directory.listing-changed</c> par l'outbox pour les cibles dont le nom affiché ou la publication change. Tout est validé en une seule transaction
/// (<see cref="DbContext.SaveChangesAsync(CancellationToken)"/>) : lignes et événements. Idempotent : un second recalcul de la même entrée ne modifie rien.
/// </summary>
internal sealed class SearchProjector(
    DirectoryDbContext context,
    IEstablishmentContextAccessor contextAccessor,
    IPractitionerEstablishmentLookup lookup,
    IAdminEstablishmentSearchReader establishments,
    IOutboxWriter outbox,
    TimeProvider timeProvider) : ISearchProjector
{
    private const string ListingRoutingKey = "directory.listing-changed";

    public async Task RebuildEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default)
    {
        using (contextAccessor.Use(establishmentId))
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var next = await BuildAsync(establishmentId, now, cancellationToken);
            var previous = await context.SearchEntries.Where(e => e.EstablishmentId == establishmentId).ToListAsync(cancellationToken);

            await PublishListingChangesAsync(establishmentId, previous, next, cancellationToken);
            Replace(previous, next);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<int> RepublishListingsAsync(CancellationToken cancellationToken = default)
    {
        // Cibles présentes dans la recherche : fiche publiée (un praticien publié dans plusieurs établissements n'est republié qu'une fois).
        var published = (await context.SearchEntries.AsNoTracking().Select(e => new { e.Kind, e.TargetId, e.DisplayName }).ToListAsync(cancellationToken))
            .GroupBy(e => (e.Kind, e.TargetId))
            .ToDictionary(g => g.Key, g => g.OrderBy(e => e.DisplayName, StringComparer.Ordinal).First().DisplayName);

        var count = 0;
        foreach (var ((kind, targetId), displayName) in published.OrderBy(p => p.Key.Kind, StringComparer.Ordinal).ThenBy(p => p.Key.TargetId))
        {
            await outbox.EnqueueAsync(ListingRoutingKey, new DirectoryListingChangedIntegrationEvent { Kind = kind, TargetId = targetId, DisplayName = displayName, Published = true }, cancellationToken);
            count++;
        }

        // Cibles connues mais non publiées : établissements existants et praticiens ayant un profil, absents de la recherche.
        foreach (var establishment in (await establishments.SearchAsync(string.Empty, int.MaxValue, cancellationToken)).OrderBy(e => e.Id))
        {
            if (published.ContainsKey((SearchKinds.Establishment, establishment.Id)))
                continue;

            await outbox.EnqueueAsync(
                ListingRoutingKey,
                new DirectoryListingChangedIntegrationEvent { Kind = SearchKinds.Establishment, TargetId = establishment.Id, DisplayName = establishment.Name, Published = false },
                cancellationToken);
            count++;
        }

        var profiles = await context.PractitionerProfiles.AsNoTracking().Select(p => new { p.ProfessionalId, p.DisplayName }).ToListAsync(cancellationToken);
        foreach (var profile in profiles.OrderBy(p => p.ProfessionalId))
        {
            if (published.ContainsKey((SearchKinds.Professional, profile.ProfessionalId)))
                continue;

            await outbox.EnqueueAsync(
                ListingRoutingKey,
                new DirectoryListingChangedIntegrationEvent { Kind = SearchKinds.Professional, TargetId = profile.ProfessionalId, DisplayName = profile.DisplayName, Published = false },
                cancellationToken);
            count++;
        }

        await context.SaveChangesAsync(cancellationToken);
        return count;
    }

    public async Task RebuildProfessionalAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        foreach (var establishmentId in await lookup.GetEstablishmentIdsAsync(professionalId, cancellationToken))
            await RebuildEstablishmentAsync(establishmentId, cancellationToken);
    }

    public async Task<int> RebuildAllAsync(CancellationToken cancellationToken = default)
    {
        var all = await establishments.SearchAsync(string.Empty, int.MaxValue, cancellationToken);
        var known = all.Select(e => e.Id).ToHashSet();
        foreach (var id in known)
            await RebuildEstablishmentAsync(id, cancellationToken);

        // Lignes des établissements disparus (supprimés) : retirées, avec le même événement de fiche dépubliée.
        var orphanIds = await context.SearchEntries.Select(e => e.EstablishmentId).Distinct().ToListAsync(cancellationToken);
        foreach (var orphanId in orphanIds.Where(id => !known.Contains(id)))
            await RebuildEstablishmentAsync(orphanId, cancellationToken);

        return known.Count;
    }

    private async Task<IReadOnlyList<SearchEntry>> BuildAsync(Guid establishmentId, DateTime now, CancellationToken cancellationToken)
    {
        var establishment = await context.Establishments.FirstOrDefaultAsync(e => e.Id == establishmentId, cancellationToken);
        if (establishment is null)
            return [];

        var sites = await context.Sites.Where(s => s.EstablishmentId == establishmentId).ToListAsync(cancellationToken);
        var settings = await context.EstablishmentSettings
            .Where(s => s.EstablishmentId == establishmentId).OrderByDescending(s => s.Version).FirstOrDefaultAsync(cancellationToken);
        var members = await context.EstablishmentPractitioners.Where(p => p.EstablishmentId == establishmentId).ToListAsync(cancellationToken);
        var professionalIds = members.Where(m => m.ProfessionalId.HasValue).Select(m => m.ProfessionalId!.Value).Distinct().ToList();
        var states = await context.ProfessionalStates.Where(s => professionalIds.Contains(s.ProfessionalId)).ToDictionaryAsync(s => s.ProfessionalId, cancellationToken);
        var profiles = await context.PractitionerProfiles.Where(p => professionalIds.Contains(p.ProfessionalId)).ToDictionaryAsync(p => p.ProfessionalId, cancellationToken);
        var acts = await context.PublicActs.Where(a => a.EstablishmentId == establishmentId).ToListAsync(cancellationToken);
        var availabilities = await context.PractitionerAvailabilities.Where(a => professionalIds.Contains(a.ProfessionalId)).ToListAsync(cancellationToken);
        var coverage = await context.CoverageCatalogStates.FirstOrDefaultAsync(cancellationToken);
        var labels = await context.ReferentialEntries.Where(r => r.Kind == ReferentialKinds.Specialties).ToDictionaryAsync(r => r.Code, r => r.Label, cancellationToken);

        return SearchProjectionBuilder.Build(
            new SearchProjectionInput(
                establishment, sites, settings, members, states, profiles, acts, availabilities,
                coverage is not null && coverage.ConventionedEstablishmentIds.Contains(establishmentId), labels),
            now);
    }

    /// <summary>Met à jour en place les lignes qui existent déjà, ajoute les nouvelles et retire celles qui ne sont plus publiables.</summary>
    private void Replace(IReadOnlyList<SearchEntry> previous, IReadOnlyList<SearchEntry> next)
    {
        var existing = previous.ToDictionary(e => (e.Kind, e.TargetId, e.SiteId));
        foreach (var entry in next)
        {
            var key = (entry.Kind, entry.TargetId, entry.SiteId);
            if (existing.Remove(key, out var current))
            {
                var tracked = context.Entry(current);
                tracked.CurrentValues.SetValues(entry);
                // Seule la date de recalcul diffère : la ligne est inchangée (un recalcul sans effet ne réécrit rien).
                if (!tracked.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(SearchEntry.UpdatedAt)))
                    tracked.State = EntityState.Unchanged;
            }
            else
            {
                context.SearchEntries.Add(entry);
            }
        }

        context.SearchEntries.RemoveRange(existing.Values);
    }

    /// <summary>Publie <c>directory.listing-changed</c> pour chaque cible dont la publication ou le nom affiché change à l'issue de ce recalcul.</summary>
    private async Task PublishListingChangesAsync(Guid establishmentId, IReadOnlyList<SearchEntry> previous, IReadOnlyList<SearchEntry> next, CancellationToken cancellationToken)
    {
        var before = previous.GroupBy(e => (e.Kind, e.TargetId)).ToDictionary(g => g.Key, g => g.First().DisplayName);
        var after = next.GroupBy(e => (e.Kind, e.TargetId)).ToDictionary(g => g.Key, g => g.First().DisplayName);

        foreach (var key in before.Keys.Union(after.Keys).OrderBy(k => k.Kind, StringComparer.Ordinal).ThenBy(k => k.TargetId))
        {
            var hadHere = before.TryGetValue(key, out var nameBefore);
            var hasHere = after.TryGetValue(key, out var nameAfter);
            if (hadHere && hasHere && nameBefore == nameAfter)
                continue;

            if (hadHere != hasHere)
            {
                // Un praticien peut être publié par un autre établissement : sa fiche ne change alors pas de publication.
                var elsewhere = await context.SearchEntries.AnyAsync(e => e.Kind == key.Kind && e.TargetId == key.TargetId && e.EstablishmentId != establishmentId, cancellationToken);
                if (elsewhere)
                    continue;
            }

            await outbox.EnqueueAsync(
                ListingRoutingKey,
                new DirectoryListingChangedIntegrationEvent { Kind = key.Kind, TargetId = key.TargetId, DisplayName = (hasHere ? nameAfter : nameBefore)!, Published = hasHere },
                cancellationToken);
        }
    }
}
