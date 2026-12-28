using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.Directory;

/// <summary>
/// Appels de l'application Patient à l'annuaire (recherche, fiches publiques, référentiels), aux favoris et au catalogue CMU. Implémentée sur le client
/// d'API généré par <see cref="DirectoryApi"/> ; les erreurs sont rendues en <see cref="ApiResult"/> (jamais d'exception métier).
/// </summary>
public interface IDirectoryApi
{
    /// <summary><c>searchDirectory</c> (anonyme).</summary>
    Task<ApiResult<DirectorySearchPage>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary><c>getProfessionalPublicProfile</c> (anonyme) : <c>404</c> <c>directory.not_found</c> pour une fiche non publiée.</summary>
    Task<ApiResult<ProfessionalProfileModel>> GetProfessionalAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary><c>getEstablishmentPublicProfile</c> (anonyme).</summary>
    Task<ApiResult<EstablishmentProfileModel>> GetEstablishmentAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary><c>listReferentials</c> (<c>specialties</c>, <c>communes</c>).</summary>
    Task<ApiResult<IReadOnlyList<ReferentialEntry>>> ListReferentialAsync(string kind, CancellationToken cancellationToken = default);

    /// <summary><c>listMyFavorites</c>.</summary>
    Task<ApiResult<IReadOnlyList<FavoriteModel>>> ListFavoritesAsync(CancellationToken cancellationToken = default);

    /// <summary><c>addFavorite</c> (<c>Idempotency-Key</c>) : <c>409</c> <c>patient.favorite_limit_reached</c> ou <c>patient.favorite_already_exists</c>.</summary>
    Task<ApiResult<FavoriteModel>> AddFavoriteAsync(string targetKind, Guid targetId, CancellationToken cancellationToken = default);

    /// <summary><c>removeFavorite</c> : <c>404</c> <c>patient.favorite_not_found</c>.</summary>
    Task<ApiResult> RemoveFavoriteAsync(Guid favoriteId, CancellationToken cancellationToken = default);

    /// <summary><c>getCoverageCatalog</c> (anonyme) : <c>404</c> <c>compliance.coverage_catalog_missing</c> tant que rien n'est importé.</summary>
    Task<ApiResult<CoverageCatalogModel>> GetCoverageCatalogAsync(CancellationToken cancellationToken = default);
}

/// <summary>Derniers résultats de recherche gardés sur l'appareil (cache « hors connexion », D10) ; aucune donnée personnelle, fiches publiques seulement.</summary>
public sealed record CachedSearch(IReadOnlyList<DirectoryEntryModel> Items, int TotalCount, DateTimeOffset SavedAt);

/// <summary>Favoris gardés sur l'appareil (cache « hors connexion »).</summary>
public sealed record CachedFavorites(IReadOnlyList<FavoriteModel> Items, DateTimeOffset SavedAt);

/// <summary>Cache local de l'annuaire, implémenté par l'application (préférences) ; un seul jeu : les derniers résultats et les derniers favoris.</summary>
public interface IDirectoryCache
{
    /// <summary>
    /// Compteur des effacements complets. Relevé <b>avant</b> une lecture du serveur puis rendu à l'écriture, il empêche une réponse arrivée après
    /// l'effacement de recréer la copie.
    /// </summary>
    int Generation { get; }

    /// <summary>Derniers résultats de la première page d'une recherche, ou <see langword="null"/>.</summary>
    CachedSearch? LoadSearch();

    /// <summary>Mémorise les résultats de la première page.</summary>
    void SaveSearch(CachedSearch search, int? generation = null);

    /// <summary>Derniers favoris reçus, ou <see langword="null"/>.</summary>
    CachedFavorites? LoadFavorites();

    /// <summary>Mémorise les favoris.</summary>
    void SaveFavorites(CachedFavorites favorites, int? generation = null);

    /// <summary>Efface les favoris en cache (fin de session : ils sont propres au patient connecté).</summary>
    void ClearFavorites();

    /// <summary>Efface le cache (déconnexion, suppression de compte).</summary>
    void Clear();
}

/// <summary>Paramètre « données réduites » de l'application (forfaits limités) : liste seule, champs réduits, aucune tuile de carte.</summary>
public interface IDataSavingSettings
{
    /// <summary>Vrai si le mode « données réduites » est actif.</summary>
    bool ReducedData { get; set; }
}

/// <summary>Position de l'appareil, demandée à l'usage (US-021) ; implémentée par l'application.</summary>
public interface ILocationProvider
{
    /// <summary>Position courante, ou <see langword="null"/> si l'autorisation est refusée ou la position indisponible.</summary>
    Task<GeoPosition?> GetCurrentAsync(CancellationToken cancellationToken = default);
}

/// <summary>Actions natives : application de cartes, partage, presse-papiers ; implémentées par l'application.</summary>
public interface INativeActions
{
    /// <summary>Ouvre l'application de cartes sur le point (<c>Map.OpenAsync</c>).</summary>
    Task OpenMapAsync(GeoPosition position, string label);

    /// <summary>Ouvre le partage natif (WhatsApp, SMS) avec un titre et un lien.</summary>
    Task ShareAsync(string title, string url);

    /// <summary>Copie un texte dans le presse-papiers.</summary>
    Task CopyAsync(string text);
}
