namespace Healthy.Shared.Application.Common;

/// <summary>
/// Écrit les événements d'intégration dans l'outbox transactionnelle, dans la même transaction de base de données que les données métier.
/// Un processeur en arrière-plan les publie ensuite vers le courtier de messages.
/// </summary>
public interface IOutboxWriter
{
    /// <summary>
    /// Met un événement en file dans l'outbox. À appeler dans la même unité de travail que l'opération métier :
    /// le commit (SaveChanges) persiste les deux dans une seule transaction.
    /// L'exchange cible n'est plus fourni par l'appelant : l'implémentation le lit dans la configuration (<c>RabbitMQ:ExchangeName</c>, défaut <c>healthy.exchange</c>).
    /// </summary>
    /// <param name="routingKey">Clé de routage (par exemple <c>patient.created</c>).</param>
    /// <param name="eventTypeName">Nom du type de l'événement, qualifié par l'assembly ou simple (pour la désérialisation).</param>
    /// <param name="payloadJson">Payload de l'événement, sérialisé en JSON.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task EnqueueAsync(string routingKey, string eventTypeName, string payloadJson, CancellationToken cancellationToken = default);
}
