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
}

/// <summary>
/// A single subscription: queue bound to the exchange with the given routing key, messages deserialized to EventType.
/// </summary>
public sealed record SubscriptionRegistration(Type EventType, string QueueName, string RoutingKey);
