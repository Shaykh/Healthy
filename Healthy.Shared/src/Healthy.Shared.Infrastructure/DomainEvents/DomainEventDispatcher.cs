using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.DomainEvents;

/// <summary>
/// Répartiteur d'événements de domaine. Pour chaque événement, il appelle séquentiellement les
/// <see cref="IDomainEventHandler{TEvent}"/> résolus dans le conteneur ; un événement sans handler est ignoré.
/// La répartition par lot utilise un cache de délégués compilés par type d'événement (pas de réflexion sur le chemin chaud).
/// </summary>
public sealed class DomainEventDispatcher(
    IServiceProvider serviceProvider,
    ILogger<DomainEventDispatcher> logger) : IDomainEventDispatcher
{
    // Lazy ensures CreateInvoker runs at most once per type when GetOrAdd is called concurrently for the same key.
    private static readonly ConcurrentDictionary<Type, Lazy<DispatchInvoker>> InvokerCache = new();

    private delegate Task DispatchInvoker(DomainEventDispatcher dispatcher, IDomainEvent domainEvent, CancellationToken cancellationToken);

    /// <summary>
    /// Appelle séquentiellement tous les <see cref="IDomainEventHandler{TEvent}"/> enregistrés pour <typeparamref name="T"/>. Toute exception est journalisée puis relevée.
    /// </summary>
    public async Task DispatchAsync<T>(T domainEvent, CancellationToken cancellationToken = default) where T : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        try
        {
            logger.LogInformation(
                "Dispatching domain event {" + LogPropertyNames.EventType + "} (OccurredOn: {OccurredOn})",
                typeof(T).Name,
                domainEvent.OccurredOn);

            foreach (var handler in serviceProvider.GetServices<IDomainEventHandler<T>>())
            {
                await handler.HandleAsync(domainEvent, cancellationToken);
            }

            logger.LogInformation("Successfully dispatched domain event {" + LogPropertyNames.EventType + "}", typeof(T).Name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching domain event {" + LogPropertyNames.EventType + "}", typeof(T).Name);
            throw;
        }
    }

    /// <summary>
    /// Répartit chaque événement non nul de la liste vers ses handlers ; ne fait rien si la liste est vide.
    /// </summary>
    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        var eventsList = domainEvents.ToList();
        if (eventsList.Count == 0)
            return;

        logger.LogInformation("Dispatching {Count} domain events", eventsList.Count);

        foreach (var domainEvent in eventsList)
        {
            if (domainEvent is null)
            {
                logger.LogWarning("Skipping null domain event in batch.");
                continue;
            }
            await DispatchEventAsync(domainEvent, cancellationToken);
        }

        logger.LogInformation("Successfully dispatched {Count} domain events", eventsList.Count);
    }

    private async Task DispatchEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        try
        {
            var eventType = domainEvent.GetType();
            var lazyInvoker = InvokerCache.GetOrAdd(eventType, static t => new Lazy<DispatchInvoker>(() => CreateInvoker(t)));
            await lazyInvoker.Value(this, domainEvent, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching domain event {" + LogPropertyNames.EventType + "}", domainEvent.GetType().Name);
            throw;
        }
    }

    /// <summary>
    /// Construit une seule fois par type d'événement un délégué d'appel typé (réflexion uniquement à la première utilisation) : aucune réflexion lors des répartitions suivantes.
    /// </summary>
    private static DispatchInvoker CreateInvoker(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);

        var dispatchMethod = typeof(DomainEventDispatcher)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .First(m => m.Name == nameof(DispatchAsync) && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);

        var closedMethod = dispatchMethod.MakeGenericMethod(eventType);

        var dispatcherParam = Expression.Parameter(typeof(DomainEventDispatcher));
        var eventParam = Expression.Parameter(typeof(IDomainEvent));
        var ctParam = Expression.Parameter(typeof(CancellationToken));
        var castEvent = Expression.Convert(eventParam, eventType);
        var call = Expression.Call(dispatcherParam, closedMethod, castEvent, ctParam);
        var lambda = Expression.Lambda<DispatchInvoker>(call, dispatcherParam, eventParam, ctParam);
        return lambda.Compile();
    }
}
