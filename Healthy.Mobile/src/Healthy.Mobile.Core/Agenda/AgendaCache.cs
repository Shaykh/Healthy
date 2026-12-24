using System.Text.Json;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;

namespace Healthy.Mobile.Core.Agenda;

/// <summary>Dernier agenda lu par établissement, pour l'affichage hors connexion marqué « Données du &lt;date&gt; » (D12).</summary>
public interface IAgendaCache
{
    /// <summary>
    /// Compteur des effacements. Relevé <b>avant</b> une lecture du serveur puis rendu à l'écriture, il empêche une réponse arrivée après
    /// l'effacement de recréer la copie.
    /// </summary>
    int Generation { get; }

    /// <summary>Dernier agenda lu de l'établissement, ou <see langword="null"/>.</summary>
    CachedAgenda? Load(Guid establishmentId);

    /// <summary>
    /// Remplace l'agenda mémorisé de l'établissement ; sans effet si <paramref name="generation"/> est donné et qu'un effacement a eu lieu depuis
    /// son relevé.
    /// </summary>
    void Save(Guid establishmentId, CachedAgenda agenda, int? generation = null);

    /// <summary>Efface tous les agendas mémorisés (déconnexion).</summary>
    void Clear();
}

/// <summary>Cache de l'agenda en JSON dans un <see cref="IKeyValueStore"/> ; les rendez-vous n'y portent que des identifiants et des horaires.</summary>
public sealed class StoredAgendaCache : IAgendaCache
{
    private const string IndexKey = "agenda.cache.index";

    private readonly IKeyValueStore _store;
    // La session peut être effacée par le rafraîchissement du jeton, hors du fil de l'interface : écriture et effacement s'excluent.
    private readonly Lock _gate = new();
    private int _generation;

    /// <summary>Crée le cache sur un stockage.</summary>
    public StoredAgendaCache(IKeyValueStore store)
    {
        _store = store;
    }

    /// <summary>Clé de l'agenda d'un établissement.</summary>
    public static string KeyFor(Guid establishmentId) => $"agenda.cache.{establishmentId:N}";

    /// <inheritdoc />
    public int Generation => Volatile.Read(ref _generation);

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
    public void Save(Guid establishmentId, CachedAgenda agenda, int? generation = null)
    {
        lock (_gate)
        {
            if (generation is not null && generation != _generation)
            {
                return;
            }

            _store.Set(KeyFor(establishmentId), JsonSerializer.Serialize(agenda));
            var index = ReadIndex();
            if (index.Add(establishmentId))
            {
                _store.Set(IndexKey, JsonSerializer.Serialize(index));
            }
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_gate)
        {
            _generation++;
            foreach (var id in ReadIndex())
            {
                _store.Remove(KeyFor(id));
            }

            _store.Remove(IndexKey);
        }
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

/// <summary>Effacement de la copie locale de l'agenda avec la session (REV-15-007).</summary>
public static class AgendaSessionCleanup
{
    /// <summary>
    /// Branche l'effacement du cache sur la session : déconnexion, expiration, révocation ou nouvelle connexion. La restauration d'une session au
    /// lancement n'efface rien.
    /// </summary>
    public static void Attach(SessionService session, Func<IAgendaCache> cache)
    {
        void Clear(object? sender, EventArgs e) => cache().Clear();

        session.SessionCleared += Clear;
        session.SessionStarted += Clear;
    }
}
