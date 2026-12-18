using Healthy.Patient.Domain.Favorites;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Patient.Infrastructure.Persistence.Repositories;

/// <summary>Implémentation EF Core de <see cref="IFavoriteRepository"/> (D8) ; les favoris sont lus et écrits sous <c>app.patient_id</c> (RLS).</summary>
public sealed class FavoriteRepository(PatientDbContext context) : IFavoriteRepository
{
    /// <inheritdoc />
    public Task<int> CountAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.Favorites.CountAsync(f => f.PatientId == patientId, cancellationToken);

    /// <inheritdoc />
    public Task<Favorite?> FindAsync(Guid patientId, Guid favoriteId, CancellationToken cancellationToken = default) =>
        context.Favorites.FirstOrDefaultAsync(f => f.PatientId == patientId && f.Id == favoriteId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> ExistsAsync(Guid patientId, string kind, Guid targetId, CancellationToken cancellationToken = default) =>
        context.Favorites.AnyAsync(f => f.PatientId == patientId && f.TargetKind == kind && f.TargetId == targetId, cancellationToken);

    /// <inheritdoc />
    public async Task AddAsync(Favorite favorite, CancellationToken cancellationToken = default) =>
        await context.Favorites.AddAsync(favorite, cancellationToken);

    /// <inheritdoc />
    public async Task<FavoriteAddOutcome> AddWithinLimitAsync(Favorite favorite, int limit, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Une reprise de la stratégie rejoue la transaction entière : l'état suivi d'une tentative précédente ne doit pas survivre.
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            // Verrou de la ligne du patient : les ajouts concurrents d'un même patient sont sérialisés (limite et doublon contrôlés sur un état stable).
            var locked = await context.Database
                .SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Patients" WHERE "Id" = {favorite.PatientId} FOR UPDATE""")
                .ToListAsync(cancellationToken);
            if (locked.Count == 0)
                throw new InvalidOperationException("The patient row is not visible under the current context; cannot lock it to add a favorite.");

            if (await context.Favorites.AnyAsync(f => f.PatientId == favorite.PatientId && f.TargetKind == favorite.TargetKind && f.TargetId == favorite.TargetId, cancellationToken))
                return FavoriteAddOutcome.AlreadyExists;
            if (await context.Favorites.CountAsync(f => f.PatientId == favorite.PatientId, cancellationToken) >= limit)
                return FavoriteAddOutcome.LimitReached;

            await context.Favorites.AddAsync(favorite, cancellationToken);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (UniqueConstraintViolationException)
            {
                // Filet de sécurité : l'index unique reste la dernière garantie du doublon.
                context.ChangeTracker.Clear();
                return FavoriteAddOutcome.AlreadyExists;
            }

            await transaction.CommitAsync(cancellationToken);
            return FavoriteAddOutcome.Added;
        });
    }

    /// <inheritdoc />
    public void Remove(Favorite favorite) => context.Favorites.Remove(favorite);

    /// <inheritdoc />
    public async Task RemoveAllAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var all = await context.Favorites.Where(f => f.PatientId == patientId).ToListAsync(cancellationToken);
        context.Favorites.RemoveRange(all);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FavoriteView>> ListAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        // Jointure à gauche : une cible absente de la projection est renvoyée indisponible (RG-028).
        var rows = await (
            from f in context.Favorites
            where f.PatientId == patientId
            join l in context.DirectoryListings on new { f.TargetKind, f.TargetId } equals new { l.TargetKind, l.TargetId } into listings
            from l in listings.DefaultIfEmpty()
            orderby f.CreatedAt, f.Id
            select new { f.Id, f.TargetId, f.TargetKind, Name = l == null ? string.Empty : l.DisplayName, Published = l != null && l.Published })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new FavoriteView(r.Id, r.TargetId, r.TargetKind, r.Name, r.Published)).ToList();
    }

    /// <inheritdoc />
    public Task<DirectoryListing?> FindListingAsync(string kind, Guid targetId, CancellationToken cancellationToken = default) =>
        context.DirectoryListings.FirstOrDefaultAsync(l => l.TargetKind == kind && l.TargetId == targetId, cancellationToken);

    /// <inheritdoc />
    public async Task AddListingAsync(DirectoryListing listing, CancellationToken cancellationToken = default) =>
        await context.DirectoryListings.AddAsync(listing, cancellationToken);
}
