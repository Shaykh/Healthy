using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Fluent builder to register integration event subscriptions and consumer options.
/// </summary>
public sealed class IntegrationEventConsumerBuilder
{
    private readonly List<SubscriptionRegistration> _subscriptions = [];
    private int _maxRetryCount = 3;
    private IReadOnlyList<TimeSpan> _retryDelays = IntegrationEventConsumerOptions.DefaultRetryDelays;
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
    /// Définit le nombre maximal de retries après la première tentative avant l'envoi en DLQ (le gestionnaire est appelé au plus <c>count + 1</c> fois). Défaut 3.
    /// </summary>
    public IntegrationEventConsumerBuilder WithMaxRetryCount(int count)
    {
        _maxRetryCount = count;
        return this;
    }

    /// <summary>
    /// Définit les délais des paliers de retry (un palier par valeur distincte, voir <see cref="IntegrationEventConsumerOptions.RetryDelays"/>). Défaut 5 s, 30 s, 2 min.
    /// </summary>
    /// <exception cref="ArgumentException">Aucun délai, ou un délai inférieur ou égal à zéro.</exception>
    public IntegrationEventConsumerBuilder WithRetryDelays(params TimeSpan[] delays)
    {
        ArgumentNullException.ThrowIfNull(delays);
        if (delays.Length == 0 || delays.Any(d => d <= TimeSpan.Zero || d.TotalMilliseconds > int.MaxValue))
            throw new ArgumentException("At least one retry delay is required and every delay must be positive.", nameof(delays));
        _retryDelays = Array.AsReadOnly(delays.ToArray());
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
    /// Demande explicitement un magasin d'idempotence. Sans appel, le magasin durable <see cref="ProcessedMessageStoreEfCore"/> est choisi par défaut (D7) si
    /// <see cref="IProcessedMessageStoreDbContext"/> est enregistré ; <see cref="ProcessedMessageStoreInMemory"/> est réservé aux tests.
    /// Pour <see cref="ProcessedMessageStoreEfCore"/>, le DbContext doit implémenter <see cref="IProcessedMessageStoreDbContext"/> et être enregistré.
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
            RetryDelays = _retryDelays,
            UseDeadLetterQueue = _useDeadLetterQueue,
            DeadLetterQueueSuffix = _deadLetterQueueSuffix,
            UseIdempotency = _useIdempotency,
            ProcessedMessageStoreType = _processedMessageStoreType
        };
}
