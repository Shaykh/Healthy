namespace Healthy.Shared.Infrastructure.Caching;

/// <summary>Issue d'une tentative de réservation d'une clé d'idempotence.</summary>
public enum IdempotencyOutcome
{
    /// <summary>La clé était libre : l'appelant la détient et doit l'exécuter, puis la terminer ou la libérer.</summary>
    Reserved,

    /// <summary>Une autre requête détient la clé et n'est pas terminée (HTTP 409).</summary>
    InProgress,

    /// <summary>La clé est déjà terminée avec la même empreinte : la réponse conservée est rejouée.</summary>
    Completed,

    /// <summary>La clé existe avec une autre empreinte de corps (HTTP 422).</summary>
    FingerprintMismatch
}

/// <summary>Réponse HTTP conservée pour être rejouée : statut, en-têtes utiles et corps.</summary>
/// <param name="StatusCode">Code de statut HTTP.</param>
/// <param name="Headers">En-têtes conservés (par exemple <c>Content-Type</c> et <c>Location</c>).</param>
/// <param name="Body">Corps de la réponse (octets).</param>
public sealed record IdempotentResponse(int StatusCode, IReadOnlyDictionary<string, string> Headers, byte[] Body);

/// <summary>Résultat de <see cref="IIdempotencyStore.TryReserveAsync"/>.</summary>
/// <param name="Outcome">Issue de la réservation.</param>
/// <param name="Token">Jeton de propriété, renseigné seulement pour <see cref="IdempotencyOutcome.Reserved"/> ; il autorise ensuite la fin ou la libération.</param>
/// <param name="Response">Réponse conservée, renseignée seulement pour <see cref="IdempotencyOutcome.Completed"/>.</param>
public sealed record IdempotencyReservation(IdempotencyOutcome Outcome, string? Token = null, IdempotentResponse? Response = null);

/// <summary>
/// Magasin des clés d'idempotence (D8). La réservation est <b>atomique</b> : sous concurrence, une seule requête obtient
/// <see cref="IdempotencyOutcome.Reserved"/> pour une clé donnée. Implémentations : Redis (<c>SET … NX PX</c>) et mémoire verrouillée (instance unique).
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Réserve la clé pour la durée <paramref name="reservationTtl"/> en y associant l'empreinte du corps, sauf si elle existe déjà.
    /// </summary>
    /// <param name="key">Clé complète (<c>idem:&lt;sub&gt;:&lt;établissement&gt;:&lt;méthode&gt;:&lt;SHA-256 du chemin et de la requête&gt;:&lt;clé&gt;</c>).</param>
    /// <param name="fingerprint">Empreinte SHA-256 du corps de la requête.</param>
    /// <param name="reservationTtl">Durée de la réservation, qui expire seule si le processus s'arrête avant la fin.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<IdempotencyReservation> TryReserveAsync(string key, string fingerprint, TimeSpan reservationTtl, CancellationToken cancellationToken = default);

    /// <summary>Conserve la réponse de la requête qui détient la réservation (<paramref name="token"/>) pendant <paramref name="retention"/>.</summary>
    Task CompleteAsync(string key, string token, IdempotentResponse response, TimeSpan retention, CancellationToken cancellationToken = default);

    /// <summary>Libère la réservation détenue (<paramref name="token"/>) : le client peut réessayer. Sans effet si la clé a changé de propriétaire ou expiré.</summary>
    Task ReleaseAsync(string key, string token, CancellationToken cancellationToken = default);
}
