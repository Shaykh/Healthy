using Healthy.Shared.Domain.Events;

namespace Healthy.Shared.Infrastructure.Tests.DomainEvents;

/// <summary>
/// Événement de domaine simple, pour tester <c>DomainEventDispatcher</c> sans dépendance à Appointment.
/// </summary>
internal record TestDomainEvent(Guid AggregateId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
