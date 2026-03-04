namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Configuration for integration event subscriptions used by the RabbitMQ consumer host.
/// </summary>
public sealed class IntegrationEventConsumerOptions
{
    /// <summary>
    /// Subscriptions (event type, queue name, routing key).
    /// </summary>
    public IReadOnlyList<SubscriptionRegistration> Subscriptions { get; init; } = [];

    /// <summary>
    /// Maximum number of delivery attempts before the message is sent to the dead-letter queue. Default 3.
    /// </summary>
    public int MaxRetryCount { get; init; } = 3;

    /// <summary>
    /// When true, main queues are declared with x-dead-letter-exchange so failed messages (after max retries) go to a DLQ. Default true.
    /// </summary>
    public bool UseDeadLetterQueue { get; init; } = true;

    /// <summary>
    /// Suffix for the dead-letter queue name (main queue name + this suffix). Default ".dlq".
    /// </summary>
    public string DeadLetterQueueSuffix { get; init; } = ".dlq";

    /// <summary>
    /// When true, messages already processed (by MessageId) are acknowledged without reprocessing. Default true.
    /// </summary>
    public bool UseIdempotency { get; init; } = true;

    /// <summary>
    /// When set, this type is registered as <see cref="IProcessedMessageStore"/> (singleton). When null, in-memory store is used.
    /// Use <see cref="ProcessedMessageStoreEfCore"/> for durable, shared idempotency across restarts and instances.
    /// </summary>
    public Type? ProcessedMessageStoreType { get; init; }
}

/// <summary>
/// A single subscription: queue bound to the exchange with the given routing key, messages deserialized to EventType.
/// </summary>
public sealed record SubscriptionRegistration(Type EventType, string QueueName, string RoutingKey);
