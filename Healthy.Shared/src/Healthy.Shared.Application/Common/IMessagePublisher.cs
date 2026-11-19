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
    /// Publie une charge utile JSON déjà sérialisée (par exemple issue de l'outbox). Utilisé par le processeur d'outbox.
    /// <paramref name="messageId"/> devient le <c>MessageId</c> AMQP (l'Id de la ligne d'outbox, stable d'une republication à l'autre) ; un GUID est généré s'il est nul.
    /// </summary>
    Task PublishJsonAsync(string payloadJson, string exchange, string routingKey, string? messageId = null, CancellationToken cancellationToken = default);
}
