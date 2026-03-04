using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Fluent builder to register integration event subscriptions and consumer options.
/// </summary>
public sealed class IntegrationEventConsumerBuilder
{
    private readonly List<SubscriptionRegistration> _subscriptions = [];
    private int _maxRetryCount = 3;
    private bool _useDeadLetterQueue = true;
    private string _deadLetterQueueSuffix = ".dlq";
    private bool _useIdempotency = true;
    private Type? _processedMessageStoreType;

    /// <summary>
    /// Adds a subscription: messages with the given routing key will be consumed from the queue and dispatched to IIntegrationEventHandler{TEvent}.
    /// </summary>
    /// <param name="queueName">Unique queue name for this consumer (e.g. "billing.appointment.completed").</param>
    /// <param name="routingKey">Routing key to bind (e.g. "appointment.completed"). Must match the key used by publishers.</param>
    public IntegrationEventConsumerBuilder AddSubscription<TEvent>(string queueName, string routingKey)
        where TEvent : IntegrationEvent
    {
        _subscriptions.Add(new SubscriptionRegistration(typeof(TEvent), queueName, routingKey));
        return this;
    }

    /// <summary>
    /// Sets the maximum number of delivery attempts before sending the message to the DLQ. Default 3.
    /// </summary>
    public IntegrationEventConsumerBuilder WithMaxRetryCount(int count)
    {
        _maxRetryCount = count;
        return this;
    }

    /// <summary>
    /// Enables or disables dead-letter queue for failed messages. Default true.
    /// </summary>
    public IntegrationEventConsumerBuilder WithDeadLetterQueue(bool use = true)
    {
        _useDeadLetterQueue = use;
        return this;
    }

    /// <summary>
    /// Sets the suffix for DLQ names (main queue name + suffix). Default ".dlq".
    /// </summary>
    public IntegrationEventConsumerBuilder WithDeadLetterQueueSuffix(string suffix)
    {
        _deadLetterQueueSuffix = suffix ?? ".dlq";
        return this;
    }

    /// <summary>
    /// Enables or disables idempotency by MessageId. Default true.
    /// </summary>
    public IntegrationEventConsumerBuilder WithIdempotency(bool use = true)
    {
        _useIdempotency = use;
        return this;
    }

    /// <summary>
    /// Uses a durable/shared processed-message store instead of in-memory. Use for multiple instances or when restarts must not reprocess messages.
    /// For <see cref="ProcessedMessageStoreEfCore"/>, ensure your DbContext implements <see cref="IProcessedMessageStoreDbContext"/> and register it.
    /// </summary>
    public IntegrationEventConsumerBuilder WithProcessedMessageStore<T>() where T : class, IProcessedMessageStore
    {
        _processedMessageStoreType = typeof(T);
        return this;
    }

    /// <summary>
    /// Builds the options. Used by <see cref="IntegrationEventConsumerServiceCollectionExtensions.AddIntegrationEventConsumer"/> and tests.
    /// </summary>
    public IntegrationEventConsumerOptions Build() =>
        new()
        {
            Subscriptions = _subscriptions,
            MaxRetryCount = _maxRetryCount,
            UseDeadLetterQueue = _useDeadLetterQueue,
            DeadLetterQueueSuffix = _deadLetterQueueSuffix,
            UseIdempotency = _useIdempotency,
            ProcessedMessageStoreType = _processedMessageStoreType
        };
}
