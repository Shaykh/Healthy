namespace Healthy.Shared.Application.Common;

/// <summary>
/// Interface for publishing messages to a message queue (e.g., RabbitMQ).
/// </summary>
public interface IMessagePublisher
{
    /// <summary>
    /// Publishes a message to the specified exchange and routing key.
    /// </summary>
    Task PublishAsync<T>(T message, string exchange, string routingKey, CancellationToken cancellationToken = default) where T : class;
}
