using System.Collections.Concurrent;

namespace Healthy.Mobile.Core.Appointments;

/// <summary>
/// Clés d'idempotence par intention (US-031 c4) : la même intention garde sa clé tant que le serveur n'a pas répondu de façon définitive (coupure réseau,
/// erreur 5xx, demande encore en cours, session expirée, trop de demandes) ; un choix différent est une autre intention. Unique dans l'application, pour survivre à la fermeture d'un écran.
/// </summary>
public sealed class IdempotencyKeys
{
    private readonly ConcurrentDictionary<object, Guid> _keys = new();

    /// <summary>Clé de l'intention, créée au premier appel. L'intention est comparée par valeur (un <c>record</c>).</summary>
    public Guid For(object intent) => _keys.GetOrAdd(intent, _ => Guid.NewGuid());

    /// <summary>
    /// Oublie la clé après une réponse définitive (succès ou refus 4xx, que le serveur rejouerait à l'identique) ; la conserve pour une coupure réseau,
    /// une erreur du serveur, une demande encore en cours, un 401 ou un 429 (qui ne disent rien de l'issue d'une première demande).
    /// </summary>
    public void Settle(object intent, Api.ApiProblem? problem)
    {
        if (problem is null || (problem.Status is >= 400 and < 500 && problem.Status != 401 && problem.Status != 429 && problem.Code != "idempotency.in_progress"))
        {
            _keys.TryRemove(intent, out _);
        }
    }
}
