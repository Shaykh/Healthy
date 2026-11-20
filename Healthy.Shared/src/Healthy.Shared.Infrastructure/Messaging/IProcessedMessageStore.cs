namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Magasin d'identifiants de messages pour l'idempotence. Appeler <see cref="TryClaimAsync"/> avant le traitement pour éviter les effets
/// en double entre instances. Deux durées de vie existent (D4) : un claim « en cours » est court, un message « traité » est conservé plus longtemps.
/// </summary>
public interface IProcessedMessageStore
{
    /// <summary>
    /// Indique si le message est enregistré et non expiré (claim en cours ou message traité).
    /// </summary>
    Task<bool> HasBeenProcessedAsync(string messageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tente de réserver le message pour qu'un seul consommateur le traite. À appeler avant le gestionnaire.
    /// Renvoie vrai si cette instance a obtenu le claim (insertion, ou reprise d'un claim expiré) ; faux si le message est déjà réservé
    /// ou traité par cette instance ou une autre : le message est alors acquitté sans traitement.
    /// </summary>
    /// <param name="messageId">Identifiant du message.</param>
    /// <param name="ttl">Durée de vie du claim ; par défaut la durée « en cours » (<c>ProcessedMessages:ClaimTtlMinutes</c>, 5 min).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<bool> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Libère le claim pour que le message puisse être redélivré et retraité. À appeler quand le traitement échoue (avant retry ou DLQ).
    /// </summary>
    Task RemoveClaimAsync(string messageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marque le message comme traité et prolonge son expiration à la durée « traité ». À appeler après un gestionnaire réussi, avant l'acquittement.
    /// </summary>
    /// <param name="messageId">Identifiant du message (par exemple le <c>MessageId</c> AMQP).</param>
    /// <param name="ttl">Durée de conservation ; par défaut la durée « traité » (<c>ProcessedMessages:ProcessedTtlDays</c>, 7 jours).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task MarkProcessedAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default);
}
