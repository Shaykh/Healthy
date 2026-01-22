namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Base class for all integration events.
/// Integration events are used for inter-service communication via message queues.
/// </summary>
public abstract record IntegrationEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
}
