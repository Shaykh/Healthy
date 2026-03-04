using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Extension methods to register integration event consumer and subscriptions.
/// </summary>
public static class IntegrationEventConsumerServiceCollectionExtensions
{
    /// <summary>
    /// Adds the RabbitMQ integration event consumer host and configures subscriptions.
    /// Registers in-memory <see cref="IProcessedMessageStore"/> and <see cref="IMessageRetryStore"/> for idempotency and retry/DLQ.
    /// For each subscription, register an <see cref="Healthy.Shared.Application.Common.IIntegrationEventHandler{TEvent}"/> in the same service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Action to add subscriptions (queue name + routing key per event type).</param>
    public static IServiceCollection AddIntegrationEventConsumer(
        this IServiceCollection services,
        Action<IntegrationEventConsumerBuilder> configure)
    {
        var builder = new IntegrationEventConsumerBuilder();
        configure(builder);
        var options = builder.Build();
        services.AddSingleton(options);
        if (options.ProcessedMessageStoreType != null)
            services.AddSingleton(typeof(IProcessedMessageStore), options.ProcessedMessageStoreType);
        else
            services.AddSingleton<IProcessedMessageStore, ProcessedMessageStoreInMemory>();
        services.AddSingleton<IMessageRetryStore, MessageRetryStoreInMemory>();
        services.AddHostedService<RabbitMQIntegrationEventConsumerHost>();
        return services;
    }
}
