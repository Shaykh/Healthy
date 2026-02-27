using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Fluent builder to register integration event subscriptions.
/// </summary>
public sealed class IntegrationEventConsumerBuilder
{
    private readonly List<SubscriptionRegistration> _subscriptions = [];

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

    internal IntegrationEventConsumerOptions Build() =>
        new() { Subscriptions = _subscriptions };
}
