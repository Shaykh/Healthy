using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.DomainEvents;

/// <summary>
/// MediatR-based implementation of domain event dispatcher.
/// Uses notification wrappers to bridge IDomainEvent (pure domain) with MediatR's INotification.
/// </summary>
public sealed class DomainEventDispatcher(
    IMediator mediator,
    ILogger<DomainEventDispatcher> logger) : IDomainEventDispatcher
{
    public async Task DispatchAsync<T>(T domainEvent, CancellationToken cancellationToken = default) where T : IDomainEvent
    {
        try
        {
            logger.LogInformation(
                "Dispatching domain event {EventType} (OccurredOn: {OccurredOn})",
                typeof(T).Name,
                domainEvent.OccurredOn);

            var notification = new DomainEventNotification<T>(domainEvent);
            await mediator.Publish(notification, cancellationToken);

            logger.LogInformation("Successfully dispatched domain event {EventType}", typeof(T).Name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching domain event {EventType}", typeof(T).Name);
            throw;
        }
    }

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        var eventsList = domainEvents.ToList();
        if (eventsList.Count == 0)
            return;

        logger.LogInformation("Dispatching {Count} domain events", eventsList.Count);

        foreach (var domainEvent in eventsList)
        {
            await DispatchEventAsync(domainEvent, cancellationToken);
        }

        logger.LogInformation("Successfully dispatched {Count} domain events", eventsList.Count);
    }

    private async Task DispatchEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        try
        {
            var methodInfo = typeof(DomainEventDispatcher)
                .GetMethods()
                .First(m => m.Name == nameof(DispatchAsync) && m.IsGenericMethod && m.GetParameters().Length == 2);

            var genericMethod = methodInfo.MakeGenericMethod(domainEvent.GetType());
            var task = (Task)genericMethod.Invoke(this, [domainEvent, cancellationToken])!;
            await task;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching domain event {EventType}", domainEvent.GetType().Name);
            throw;
        }
    }
}
