using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Infrastructure.DomainEvents;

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

            // Wrap the domain event in a notification wrapper that implements INotification
            var notification = new DomainEventNotification<T>(domainEvent);
            await mediator.Publish(notification, cancellationToken);

            logger.LogInformation(
                "Successfully dispatched domain event {EventType}",
                typeof(T).Name);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error dispatching domain event {EventType}",
                typeof(T).Name);
            throw;
        }
    }

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        var eventsList = domainEvents.ToList();

        if (eventsList.Count == 0)
            return;

        logger.LogInformation(
            "Dispatching {Count} domain events",
            eventsList.Count);

        // Dispatch all events sequentially to maintain order
        foreach (var domainEvent in eventsList)
        {
            await DispatchEventAsync(domainEvent, cancellationToken);
        }

        logger.LogInformation(
            "Successfully dispatched {Count} domain events",
            eventsList.Count);
    }

    private async Task DispatchEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        try
        {
            // Use reflection to call the generic DispatchAsync<T> method
            // Get the generic method definition first
            var methodInfo = typeof(DomainEventDispatcher)
                .GetMethods()
                .First(m => m.Name == nameof(DispatchAsync) && m.IsGenericMethod && m.GetParameters().Length == 2);

            // Make it generic with the specific event type
            var genericMethod = methodInfo.MakeGenericMethod(domainEvent.GetType());

            // Invoke the method
            var task = (Task)genericMethod.Invoke(this, [domainEvent, cancellationToken])!;
            await task;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error dispatching domain event {EventType}",
                domainEvent.GetType().Name);
            throw;
        }
    }
}
