using Healthy.Patient.Domain.Favorites;
using Healthy.Patient.Domain.Repositories;

namespace Healthy.Patient.Application.Tests.Favorites;

/// <summary>Dépôt mémoire des favoris et de la projection <c>directory_listings</c> (la RLS est couverte par les tests d'intégration).</summary>
public sealed class InMemoryFavoriteRepository : IFavoriteRepository
{
    public List<Favorite> Favorites { get; } = [];
    public List<DirectoryListing> Listings { get; } = [];

    public Task<int> CountAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Favorites.Count(f => f.PatientId == patientId));

    public Task<Favorite?> FindAsync(Guid patientId, Guid favoriteId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Favorites.FirstOrDefault(f => f.PatientId == patientId && f.Id == favoriteId));

    public Task<bool> ExistsAsync(Guid patientId, string kind, Guid targetId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Favorites.Any(f => f.PatientId == patientId && f.TargetKind == kind && f.TargetId == targetId));

    public Task AddAsync(Favorite favorite, CancellationToken cancellationToken = default)
    {
        Favorites.Add(favorite);
        return Task.CompletedTask;
    }

    public void Remove(Favorite favorite) => Favorites.Remove(favorite);

    public Task RemoveAllAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        Favorites.RemoveAll(f => f.PatientId == patientId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<FavoriteView>> ListAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var views = Favorites
            .Where(f => f.PatientId == patientId)
            .OrderBy(f => f.CreatedAt)
            .Select(f =>
            {
                var listing = Listings.FirstOrDefault(l => l.TargetKind == f.TargetKind && l.TargetId == f.TargetId);
                return new FavoriteView(f.Id, f.TargetId, f.TargetKind, listing?.DisplayName ?? string.Empty, listing?.Published ?? false);
            })
            .ToList();
        return Task.FromResult<IReadOnlyList<FavoriteView>>(views);
    }

    public Task<DirectoryListing?> FindListingAsync(string kind, Guid targetId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Listings.FirstOrDefault(l => l.TargetKind == kind && l.TargetId == targetId));

    public Task AddListingAsync(DirectoryListing listing, CancellationToken cancellationToken = default)
    {
        Listings.Add(listing);
        return Task.CompletedTask;
    }
}
