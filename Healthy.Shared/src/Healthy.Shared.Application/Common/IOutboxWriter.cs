using Healthy.Shared.IntegrationEvents;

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
    /// L'implémentation complète l'enveloppe v2 de l'événement (<c>Producer</c>, <c>CorrelationId</c>, <c>EstablishmentId</c> s'il est absent,
    /// <c>DataClassification</c> déduite de <see cref="EventClassificationAttribute"/>), le sérialise avec <see cref="IntegrationEventJson.Options"/>
    /// et lit l'exchange cible dans la configuration (<c>RabbitMQ:ExchangeName</c>, défaut <c>healthy.exchange</c>).
    /// </summary>
    /// <typeparam name="TEvent">Type de l'événement d'intégration ; il doit porter <see cref="EventClassificationAttribute"/>.</typeparam>
    /// <param name="routingKey">Routing key (par exemple <c>patient.created</c>).</param>
    /// <param name="integrationEvent">Événement à publier.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent;
}
