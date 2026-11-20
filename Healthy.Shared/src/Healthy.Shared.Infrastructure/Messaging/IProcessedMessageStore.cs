namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Magasin d'identifiants de messages pour l'idempotence. Appeler <see cref="TryClaimAsync"/> avant le traitement pour éviter les effets
/// en double entre instances. Deux durées de vie existent (D4) : un claim « en cours » est court, un message « traité » est conservé plus longtemps.
/// Un enregistrement est dans l'un de deux états : « en cours » (claim posé, pas encore traité) ou « traité » (<see cref="MarkProcessedAsync"/>).
/// </summary>
public interface IProcessedMessageStore
{
    /// <summary>
    /// Indique si le message est enregistré et non expiré (claim en cours ou message traité).
    /// </summary>
    Task<bool> HasBeenProcessedAsync(string messageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tente de réserver le message pour qu'un seul consommateur le traite. À appeler avant le gestionnaire. Le résultat distingue trois cas
    /// (REV-02-001) : <see cref="ClaimResult.Claimed"/> (insertion, ou reprise d'un enregistrement expiré), <see cref="ClaimResult.InProgress"/>
    /// (claim non expiré, message non traité : ne pas acquitter) et <see cref="ClaimResult.AlreadyProcessed"/> (message traité : acquitter).
    /// </summary>
    /// <param name="messageId">Identifiant du message.</param>
    /// <param name="ttl">Durée de vie du claim ; par défaut la durée « en cours » (<c>ProcessedMessages:ClaimTtlMinutes</c>, 5 min).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<ClaimResult> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default);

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
