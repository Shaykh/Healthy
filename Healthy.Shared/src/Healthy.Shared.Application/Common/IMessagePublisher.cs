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

    /// <summary>
    /// Publishes a pre-serialized JSON payload (e.g. from outbox). Used by the outbox processor.
    /// <paramref name="messageId"/> devient le <c>MessageId</c> AMQP (l'Id de la ligne d'outbox, stable dés republications) ; un GUID est généré s'il est nul.
    /// </summary>
    Task PublishJsonAsync(string payloadJson, string exchange, string routingKey, string? messageId = null, CancellationToken cancellationToken = default);
}
