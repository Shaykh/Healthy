using System.Text.Json;
using Healthy.Mobile.Core.Directory;

namespace Healthy.Mobile.Core.Agenda;

/// <summary>Dernier agenda lu par établissement, pour l'affichage hors connexion marqué « Données du &lt;date&gt; » (D12).</summary>
public interface IAgendaCache
{
    /// <summary>Dernier agenda lu de l'établissement, ou <see langword="null"/>.</summary>
    CachedAgenda? Load(Guid establishmentId);

    /// <summary>Remplace l'agenda mémorisé de l'établissement.</summary>
    void Save(Guid establishmentId, CachedAgenda agenda);

    /// <summary>Efface tous les agendas mémorisés (déconnexion).</summary>
    void Clear();
}

/// <summary>Cache de l'agenda en JSON dans un <see cref="IKeyValueStore"/> ; les rendez-vous n'y portent que des identifiants et des horaires.</summary>
public sealed class StoredAgendaCache : IAgendaCache
{
    private const string IndexKey = "agenda.cache.index";

    private readonly IKeyValueStore _store;

    /// <summary>Crée le cache sur un stockage.</summary>
    public StoredAgendaCache(IKeyValueStore store)
    {
        _store = store;
    }

    /// <summary>Clé de l'agenda d'un établissement.</summary>
    public static string KeyFor(Guid establishmentId) => $"agenda.cache.{establishmentId:N}";

    /// <inheritdoc />
    public CachedAgenda? Load(Guid establishmentId)
    {
        var json = _store.Get(KeyFor(establishmentId));
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<CachedAgenda>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Save(Guid establishmentId, CachedAgenda agenda)
    {
        _store.Set(KeyFor(establishmentId), JsonSerializer.Serialize(agenda));
        var index = ReadIndex();
        if (index.Add(establishmentId))
        {
            _store.Set(IndexKey, JsonSerializer.Serialize(index));
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        foreach (var id in ReadIndex())
        {
            _store.Remove(KeyFor(id));
        }

        _store.Remove(IndexKey);
    }

    private HashSet<Guid> ReadIndex()
    {
        try
        {
            return JsonSerializer.Deserialize<HashSet<Guid>>(_store.Get(IndexKey) ?? "[]") ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
