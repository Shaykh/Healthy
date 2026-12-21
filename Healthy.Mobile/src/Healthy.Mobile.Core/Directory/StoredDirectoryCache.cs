using System.Text.Json;

namespace Healthy.Mobile.Core.Directory;

/// <summary>Stockage clé-valeur de l'appareil (préférences), implémenté par l'application.</summary>
public interface IKeyValueStore
{
    /// <summary>Valeur d'une clé, ou <see langword="null"/>.</summary>
    string? Get(string key);

    /// <summary>Écrit une valeur.</summary>
    void Set(string key, string value);

    /// <summary>Supprime une clé.</summary>
    void Remove(string key);
}

/// <summary>Cache de l'annuaire en JSON dans un <see cref="IKeyValueStore"/> : fiches publiques seulement, jamais de donnée de santé (D10).</summary>
public sealed class StoredDirectoryCache : IDirectoryCache
{
    /// <summary>Clé des derniers résultats.</summary>
    public const string SearchKey = "directory.cache.search";

    /// <summary>Clé des derniers favoris.</summary>
    public const string FavoritesKey = "directory.cache.favorites";

    private readonly IKeyValueStore _store;

    /// <summary>Crée le cache sur un stockage.</summary>
    public StoredDirectoryCache(IKeyValueStore store)
    {
        _store = store;
    }

    /// <inheritdoc />
    public CachedSearch? LoadSearch() => Read<CachedSearch>(SearchKey);

    /// <inheritdoc />
    public void SaveSearch(CachedSearch search) => _store.Set(SearchKey, JsonSerializer.Serialize(search));

    /// <inheritdoc />
    public CachedFavorites? LoadFavorites() => Read<CachedFavorites>(FavoritesKey);

    /// <inheritdoc />
    public void SaveFavorites(CachedFavorites favorites) => _store.Set(FavoritesKey, JsonSerializer.Serialize(favorites));

    /// <inheritdoc />
    public void ClearFavorites() => _store.Remove(FavoritesKey);

    /// <inheritdoc />
    public void Clear()
    {
        _store.Remove(SearchKey);
        _store.Remove(FavoritesKey);
    }

    /// <summary>Lit une entrée ; un contenu illisible (version antérieure, corruption) vaut « pas de cache ».</summary>
    private T? Read<T>(string key)
        where T : class
    {
        var json = _store.Get(key);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
