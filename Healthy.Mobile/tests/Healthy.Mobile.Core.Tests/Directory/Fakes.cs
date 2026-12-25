using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>Port de l'annuaire contrôlé par les tests : chaque résultat est réglable, chaque appel est compté.</summary>
internal sealed class FakeDirectoryApi : IDirectoryApi
{
    public static ApiProblem Problem(string code, int status = 400) => new() { Code = code, Status = status };

    public static DirectoryEntryModel Entry(string name, GeoPosition? position = null, Guid? id = null) =>
        new(DirectoryKinds.Professional, id ?? Guid.NewGuid(), Guid.NewGuid(), name, ["PED"], "Yopougon", null, "Pres de la pharmacie", null, 5000, false, true, position);

    public Func<SearchCriteria, ApiResult<DirectorySearchPage>> SearchHandler { get; set; } =
        criteria => ApiResult<DirectorySearchPage>.Success(new DirectorySearchPage([Entry("Dr Kouassi")], 1, criteria.Page, SearchCriteria.DefaultPageSize));

    public List<SearchCriteria> Searches { get; } = [];

    /// <summary>Retient la réponse d'une lecture ou d'un retrait tant qu'il n'est pas complété (session effacée entre-temps).</summary>
    public TaskCompletionSource? SearchGate { get; set; }

    public TaskCompletionSource? FavoritesGate { get; set; }

    public TaskCompletionSource? RemoveGate { get; set; }

    public ApiResult<ProfessionalProfileModel> Professional { get; set; } = ApiResult<ProfessionalProfileModel>.Success(
        new ProfessionalProfileModel(Guid.NewGuid(), "Dr Kouassi", "Medecin", "female", null, true, 15000, ["PED"], [], [], []));

    public ApiResult<EstablishmentProfileModel> Establishment { get; set; } = ApiResult<EstablishmentProfileModel>.Success(
        new EstablishmentProfileModel(Guid.NewGuid(), "Clinique Soleil", "clinic", true, true, [], [], [], []));

    public ApiResult<IReadOnlyList<ReferentialEntry>> Referential { get; set; } =
        ApiResult<IReadOnlyList<ReferentialEntry>>.Success([new ReferentialEntry("YOP", "Yopougon")]);

    public List<string> ReferentialKinds { get; } = [];

    public ApiResult<IReadOnlyList<FavoriteModel>> Favorites { get; set; } = ApiResult<IReadOnlyList<FavoriteModel>>.Success([]);

    public int FavoritesCalls { get; private set; }

    public Func<string, Guid, ApiResult<FavoriteModel>> AddHandler { get; set; } =
        (kind, id) => ApiResult<FavoriteModel>.Success(new FavoriteModel(Guid.NewGuid(), kind, id, "Dr Kouassi", true));

    public List<(string Kind, Guid Id)> Added { get; } = [];

    public ApiResult RemoveResult { get; set; } = ApiResult.Success();

    public List<Guid> Removed { get; } = [];

    public ApiResult<CoverageCatalogModel> Catalog { get; set; } = ApiResult<CoverageCatalogModel>.Success(
        new CoverageCatalogModel("recette, fictif", new DateOnly(2026, 12, 1), new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero),
            [new CoveredServiceModel("CONS", "Consultation generale", 0.3), new CoveredServiceModel("LAB", "Analyses", null)], [Guid.NewGuid(), Guid.NewGuid()]));

    public async Task<ApiResult<DirectorySearchPage>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        Searches.Add(criteria);
        await (SearchGate?.Task ?? Task.CompletedTask);
        return SearchHandler(criteria);
    }

    public Task<ApiResult<ProfessionalProfileModel>> GetProfessionalAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Professional);

    public Task<ApiResult<EstablishmentProfileModel>> GetEstablishmentAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Establishment);

    public Task<ApiResult<IReadOnlyList<ReferentialEntry>>> ListReferentialAsync(string kind, CancellationToken cancellationToken = default)
    {
        ReferentialKinds.Add(kind);
        return Task.FromResult(Referential);
    }

    public async Task<ApiResult<IReadOnlyList<FavoriteModel>>> ListFavoritesAsync(CancellationToken cancellationToken = default)
    {
        FavoritesCalls++;
        await (FavoritesGate?.Task ?? Task.CompletedTask);
        return Favorites;
    }

    public Task<ApiResult<FavoriteModel>> AddFavoriteAsync(string targetKind, Guid targetId, CancellationToken cancellationToken = default)
    {
        Added.Add((targetKind, targetId));
        return Task.FromResult(AddHandler(targetKind, targetId));
    }

    public async Task<ApiResult> RemoveFavoriteAsync(Guid favoriteId, CancellationToken cancellationToken = default)
    {
        Removed.Add(favoriteId);
        await (RemoveGate?.Task ?? Task.CompletedTask);
        return RemoveResult;
    }

    public Task<ApiResult<CoverageCatalogModel>> GetCoverageCatalogAsync(CancellationToken cancellationToken = default) => Task.FromResult(Catalog);
}

internal sealed class FakeDirectoryCache : IDirectoryCache
{
    public CachedSearch? Search { get; set; }

    public CachedFavorites? Favorites { get; set; }

    public bool Cleared { get; private set; }

    public int Generation { get; private set; }

    public bool FavoritesCleared { get; private set; }

    public void ClearFavorites()
    {
        FavoritesCleared = true;
        Favorites = null;
    }

    public CachedSearch? LoadSearch() => Search;

    public void SaveSearch(CachedSearch search, int? generation = null)
    {
        if (generation is null || generation == Generation)
        {
            Search = search;
        }
    }

    public CachedFavorites? LoadFavorites() => Favorites;

    public void SaveFavorites(CachedFavorites favorites, int? generation = null)
    {
        if (generation is null || generation == Generation)
        {
            Favorites = favorites;
        }
    }

    public void Clear()
    {
        Cleared = true;
        Generation++;
        Search = null;
        Favorites = null;
    }
}

internal sealed class FakeDataSaving : IDataSavingSettings
{
    public bool ReducedData { get; set; }
}

internal sealed class FakeLocation : ILocationProvider
{
    public GeoPosition? Position { get; set; } = new(5.3364, -4.0267);

    public int Calls { get; private set; }

    public Task<GeoPosition?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(Position);
    }
}

internal sealed class FakeActions : INativeActions
{
    public List<(GeoPosition Position, string Label)> Maps { get; } = [];

    public List<(string Title, string Url)> Shared { get; } = [];

    public List<string> Copied { get; } = [];

    public Task OpenMapAsync(GeoPosition position, string label)
    {
        Maps.Add((position, label));
        return Task.CompletedTask;
    }

    public Task ShareAsync(string title, string url)
    {
        Shared.Add((title, url));
        return Task.CompletedTask;
    }

    public Task CopyAsync(string text)
    {
        Copied.Add(text);
        return Task.CompletedTask;
    }
}

internal sealed class FakeTokens : IAccessTokenSource
{
    public string? AccessToken { get; set; } = "token";

    public DateTimeOffset? AccessTokenExpiresAt => null;

    public Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
