namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Configuration des abonnements aux événements d'intégration utilisés par l'hôte de consommation RabbitMQ.
/// </summary>
public sealed class IntegrationEventConsumerOptions
{
    /// <summary>
    /// Abonnements (type d'événement, nom de file, routing key).
    /// </summary>
    public IReadOnlyList<SubscriptionRegistration> Subscriptions { get; init; } = [];

    /// <summary>
    /// Nombre maximal de <b>retries après la première tentative</b> (décision D10) : le handler est appelé au plus
    /// <c>MaxRetryCount + 1</c> fois (4 avec la valeur par défaut) avant l'envoi du message en file morte (DLQ). Le compteur est porté
    /// par l'en-tête <c>x-retry-count</c> du message. Défaut 3.
    /// </summary>
    public int MaxRetryCount { get; init; } = 3;

    /// <summary>
    /// Délais des paliers de retry (un palier par valeur distincte). Au retry <c>n</c> (à partir de 0), le message attend
    /// <c>RetryDelays[min(n, dernier)]</c> dans la file <c>&lt;file&gt;.retry.&lt;délai en ms&gt;ms</c>. Défaut 5 s, 30 s, 2 min.
    /// </summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } = DefaultRetryDelays;

    /// <summary>Délais de retry par défaut : 5 s, 30 s, 2 min.</summary>
    public static readonly IReadOnlyList<TimeSpan> DefaultRetryDelays =
        Array.AsReadOnly([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)]);

    /// <summary>
    /// Si <see langword="true"/> (défaut), les messages en échec définitif sont envoyés en file morte : une copie confirmée est publiée dans
    /// <c>&lt;file&gt;.dlq</c> avant l'acquittement de l'original (décision D11). Les files principales continuent d'être déclarées avec
    /// l'argument <c>x-dead-letter-exchange</c> (DLX <c>healthy.dlx</c>) uniquement pour rester compatibles avec les files déjà existantes.
    /// </summary>
    public bool UseDeadLetterQueue { get; init; } = true;

    /// <summary>
    /// Suffixe du nom de la file DLQ (nom de la file principale + ce suffixe). Défaut : <c>.dlq</c>.
    /// </summary>
    public string DeadLetterQueueSuffix { get; init; } = ".dlq";

    /// <summary>
    /// Si <see langword="true"/>, les messages déjà traités (identifiés par <c>MessageId</c>) sont acquittés sans être retraités. Défaut : <see langword="true"/>.
    /// </summary>
    public bool UseIdempotency { get; init; } = true;

    /// <summary>
    /// Type enregistré comme <see cref="IProcessedMessageStore"/> (singleton) quand il est demandé explicitement. Quand il vaut <see langword="null"/>,
    /// <c>AddIntegrationEventConsumer</c> choisit <see cref="ProcessedMessageStoreEfCore"/> si <see cref="IProcessedMessageStoreDbContext"/> est enregistré (D7), sinon il échoue.
    /// </summary>
    public Type? ProcessedMessageStoreType { get; init; }
}

/// <summary>
/// Un abonnement : file liée à l'exchange avec la routing key donnée ; les messages sont désérialisés en <c>EventType</c>.
/// </summary>
public sealed record SubscriptionRegistration(Type EventType, string QueueName, string RoutingKey);
