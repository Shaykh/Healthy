using System.Text.Json;
using Healthy.Mobile.Core.Authentication;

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
    // La session peut être effacée par le rafraîchissement du jeton, hors du fil de l'interface : écriture et effacement s'excluent.
    private readonly Lock _gate = new();
    private int _generation;

    /// <summary>Crée le cache sur un stockage.</summary>
    public StoredDirectoryCache(IKeyValueStore store)
    {
        _store = store;
    }

    /// <inheritdoc />
    public int Generation => Volatile.Read(ref _generation);

    /// <inheritdoc />
    public CachedSearch? LoadSearch() => Read<CachedSearch>(SearchKey);

    /// <inheritdoc />
    public void SaveSearch(CachedSearch search, int? generation = null) => Write(SearchKey, search, generation);

    /// <inheritdoc />
    public CachedFavorites? LoadFavorites() => Read<CachedFavorites>(FavoritesKey);

    /// <inheritdoc />
    public void SaveFavorites(CachedFavorites favorites, int? generation = null) => Write(FavoritesKey, favorites, generation);

    /// <inheritdoc />
    public void ClearFavorites() => _store.Remove(FavoritesKey);

    /// <inheritdoc />
    public void Clear()
    {
        lock (_gate)
        {
            _generation++;
            _store.Remove(SearchKey);
            _store.Remove(FavoritesKey);
        }
    }

    private void Write<T>(string key, T value, int? generation)
    {
        lock (_gate)
        {
            if (generation is null || generation == _generation)
            {
                _store.Set(key, JsonSerializer.Serialize(value));
            }
        }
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

/// <summary>Effacement de la copie locale de l'annuaire avec la session : la dernière recherche peut révéler un besoin de santé.</summary>
public static class DirectorySessionCleanup
{
    /// <summary>Branche l'effacement du cache sur la session : déconnexion, expiration, suppression du compte ou nouvelle connexion.</summary>
    public static void Attach(SessionService session, Func<IDirectoryCache> cache)
    {
        void Clear(object? sender, EventArgs e) => cache().Clear();

        session.SessionCleared += Clear;
        session.SessionStarted += Clear;
    }
}
