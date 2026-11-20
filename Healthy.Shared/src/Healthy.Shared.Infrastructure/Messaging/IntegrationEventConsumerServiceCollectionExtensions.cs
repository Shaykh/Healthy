using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Extension methods to register integration event consumer and subscriptions.
/// </summary>
public static class IntegrationEventConsumerServiceCollectionExtensions
{
    /// <summary>
    /// Adds the RabbitMQ integration event consumer host and configures subscriptions.
    /// Le magasin d'idempotence est <b>durable par défaut</b> (D7) : <see cref="ProcessedMessageStoreEfCore"/> est enregistré dès que
    /// <see cref="IProcessedMessageStoreDbContext"/> est déjà enregistré dans <paramref name="services"/> (appeler cette méthode après l'enregistrement du DbContext).
    /// S'il est absent et qu'aucun magasin n'est demandé explicitement, une <see cref="InvalidOperationException"/> est levée au démarrage.
    /// Le magasin en mémoire n'est utilisé que sur demande explicite (<c>WithProcessedMessageStore&lt;ProcessedMessageStoreInMemory&gt;()</c>, réservé aux tests),
    /// ou quand l'idempotence est désactivée (<c>WithIdempotency(false)</c>, le magasin n'est alors jamais appelé).
    /// Avec le magasin durable, la purge des lignes expirées (<see cref="ProcessedMessagePurgeHostedService"/>) est enregistrée et les options
    /// <see cref="ProcessedMessageOptions"/> sont liées à la section <c>ProcessedMessages</c>.
    /// Le compteur de retry voyage dans l'en-tête <c>x-retry-count</c> du message.
    /// For each subscription, register an <see cref="Healthy.Shared.Application.Common.IIntegrationEventHandler{TEvent}"/> in the same service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Action to add subscriptions (queue name + routing key per event type).</param>
    /// <exception cref="InvalidOperationException">Aucun magasin durable disponible et aucun magasin demandé explicitement.</exception>
    public static IServiceCollection AddIntegrationEventConsumer(
        this IServiceCollection services,
        Action<IntegrationEventConsumerBuilder> configure)
    {
        var builder = new IntegrationEventConsumerBuilder();
        configure(builder);
        var options = builder.Build();
        services.AddSingleton(options);

        var storeType = options.ProcessedMessageStoreType;
        if (storeType is null)
        {
            if (!options.UseIdempotency)
                storeType = typeof(ProcessedMessageStoreInMemory);
            else if (services.Any(d => d.ServiceType == typeof(IProcessedMessageStoreDbContext)))
                storeType = typeof(ProcessedMessageStoreEfCore);
            else
                throw new InvalidOperationException(
                    "No durable processed-message store is available: register a DbContext implementing IProcessedMessageStoreDbContext " +
                    "(services.AddScoped<IProcessedMessageStoreDbContext>(...)) before calling AddIntegrationEventConsumer, " +
                    "or request the in-memory store explicitly with WithProcessedMessageStore<ProcessedMessageStoreInMemory>() (tests only).");
        }

        services.AddSingleton(typeof(IProcessedMessageStore), storeType);

        if (storeType == typeof(ProcessedMessageStoreEfCore))
        {
            services.AddOptions<ProcessedMessageOptions>().BindConfiguration(ProcessedMessageOptions.SectionName);
            services.AddHostedService<ProcessedMessagePurgeHostedService>();
        }

        services.AddHostedService<RabbitMQIntegrationEventConsumerHost>();
        return services;
    }
}
