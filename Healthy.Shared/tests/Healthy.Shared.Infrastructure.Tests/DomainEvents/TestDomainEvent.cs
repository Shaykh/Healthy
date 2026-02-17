using Healthy.Shared.Domain.Events;

namespace Healthy.Shared.Infrastructure.Tests.DomainEvents;

/// <summary>
/// Simple domain event for testing DomainEventDispatcher without Appointment dependency.
/// </summary>
internal record TestDomainEvent(Guid AggregateId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
