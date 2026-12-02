using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Handler d'un événement d'intégration consommé depuis le bus de messages (par exemple RabbitMQ).
/// À implémenter dans un service pour réagir aux événements publiés par les autres microservices.
/// </summary>
public interface IIntegrationEventHandler<in TEvent> where TEvent : IntegrationEvent
{
    /// <summary>
    /// Traite l'événement d'intégration.
    /// </summary>
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken = default);
}
