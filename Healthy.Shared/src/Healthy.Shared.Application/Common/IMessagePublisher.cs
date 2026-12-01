namespace Healthy.Shared.Application.Common;

/// <summary>
/// Publication de messages vers le courtier (par exemple RabbitMQ).
/// </summary>
public interface IMessagePublisher
{
    /// <summary>
    /// Publie un message sur l'exchange indiqué avec la routing key indiquée.
    /// </summary>
    Task PublishAsync<T>(T message, string exchange, string routingKey, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// Publie un payload JSON déjà sérialisé (par exemple issu de l'outbox). Utilisé par le processeur d'outbox.
    /// <paramref name="messageId"/> devient le <c>MessageId</c> AMQP (l'identifiant de la ligne d'outbox, stable d'une republication à l'autre) ; un GUID est généré s'il vaut <see langword="null"/>.
    /// </summary>
    Task PublishJsonAsync(string payloadJson, string exchange, string routingKey, string? messageId = null, CancellationToken cancellationToken = default);
}
