using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Builder fluide pour enregistrer les abonnements aux événements d'intégration et les options du consommateur.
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
    /// Ajoute un abonnement : les messages portant la routing key donnée sont consommés depuis la file et répartis vers <c>IIntegrationEventHandler&lt;TEvent&gt;</c>.
    /// </summary>
    /// <param name="queueName">Nom de file unique pour ce consommateur (par exemple <c>billing.appointment.completed</c>).</param>
    /// <param name="routingKey">Routing key à lier (par exemple <c>appointment.completed</c>) ; doit correspondre à celle utilisée par les producteurs.</param>
    public IntegrationEventConsumerBuilder AddSubscription<TEvent>(string queueName, string routingKey)
        where TEvent : IntegrationEvent
    {
        _subscriptions.Add(new SubscriptionRegistration(typeof(TEvent), queueName, routingKey));
        return this;
    }

    /// <summary>
    /// Définit le nombre maximal de retries après la première tentative avant l'envoi en DLQ (le handler est appelé au plus <c>count + 1</c> fois). Défaut 3.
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
    /// Active ou désactive la file de messages en échec (dead-letter queue, DLQ). Défaut : activée.
    /// </summary>
    public IntegrationEventConsumerBuilder WithDeadLetterQueue(bool use = true)
    {
        _useDeadLetterQueue = use;
        return this;
    }

    /// <summary>
    /// Définit le suffixe du nom des files DLQ (nom de la file principale + suffixe). Défaut : <c>.dlq</c>.
    /// </summary>
    public IntegrationEventConsumerBuilder WithDeadLetterQueueSuffix(string suffix)
    {
        _deadLetterQueueSuffix = suffix ?? ".dlq";
        return this;
    }

    /// <summary>
    /// Active ou désactive l'idempotence par <c>MessageId</c>. Défaut : activée.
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
    /// Construit les options. Utilisé par <see cref="IntegrationEventConsumerServiceCollectionExtensions.AddIntegrationEventConsumer"/> et par les tests.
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
