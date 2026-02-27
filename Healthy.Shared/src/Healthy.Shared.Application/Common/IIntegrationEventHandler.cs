using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Handler for integration events consumed from the message bus (e.g. RabbitMQ).
/// Implement this in a service to react to events published by other microservices.
/// </summary>
public interface IIntegrationEventHandler<in TEvent> where TEvent : IntegrationEvent
{
    /// <summary>
    /// Handles the integration event.
    /// </summary>
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken = default);
}
