namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Lit et met à jour l'outbox (utilisé par le processeur d'outbox).
/// Implémenté par contexte borné à partir du DbContext du contexte.
/// </summary>
public interface IOutboxStore
{
    /// <summary>
    /// Réserve atomiquement (bail) jusqu'à <paramref name="batchSize"/> messages en attente pour <paramref name="instanceId"/> et les renvoie.
    /// Un message est réservable s'il n'est pas traité et que son bail est libre ou expiré ; les lignes réservées par une autre instance sont ignorées.
    /// </summary>
    /// <param name="batchSize">Nombre maximal de messages à réserver.</param>
    /// <param name="maxAttempts">Si renseigné, seuls les messages dont <c>AttemptCount</c> est inférieur à cette valeur sont renvoyés. Si nul, tous les messages non traités sont retentés.</param>
    /// <param name="instanceId">Identifiant de l'instance de processeur qui réserve (stocké dans <c>LockedBy</c>).</param>
    /// <param name="leaseDuration">Durée du bail ; à son expiration, une autre instance peut réserver de nouveau les lignes.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<IReadOnlyList<OutboxMessageRecord>> ClaimPendingAsync(int batchSize, int? maxAttempts, string instanceId, TimeSpan leaseDuration, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marque la ligne comme traitée. L'opération est inconditionnelle (la publication a bien eu lieu), mais le bail
    /// (<c>LockedUntilUtc</c>) n'est libéré que si la ligne est toujours détenue par <paramref name="instanceId"/> : le bail d'une autre instance est préservé.
    /// </summary>
    /// <param name="id">Identifiant de la ligne d'outbox.</param>
    /// <param name="instanceId">Identifiant de l'instance qui a publié la ligne.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task MarkProcessedAsync(Guid id, string instanceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comptabilise un échec de publication (<c>AttemptCount</c>, <c>Error</c>) et libère le bail, <b>uniquement</b> si la ligne est encore
    /// détenue par <paramref name="instanceId"/> et non traitée. Sinon (bail repris par une autre instance, ligne déjà traitée), l'appel est sans effet.
    /// </summary>
    /// <param name="id">Identifiant de la ligne d'outbox.</param>
    /// <param name="instanceId">Identifiant de l'instance qui a échoué à publier la ligne.</param>
    /// <param name="error">Message d'erreur (tronqué à 2000 caractères).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task MarkFailedAsync(Guid id, string instanceId, string error, CancellationToken cancellationToken = default);
}
