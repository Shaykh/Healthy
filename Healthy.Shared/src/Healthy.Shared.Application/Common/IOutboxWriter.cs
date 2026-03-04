namespace Healthy.Shared.Application.Common;

/// <summary>
/// Writes integration events to the transactional outbox (same DB transaction as business data).
/// A background processor later publishes them to the message broker.
/// </summary>
public interface IOutboxWriter
{
    /// <summary>
    /// Enqueues an event to the outbox. Must be called within the same unit of work as the business operation;
    /// commit (SaveChanges) will persist both in one transaction.
    /// </summary>
    /// <param name="exchange">Target exchange (e.g. healthy.exchange).</param>
    /// <param name="routingKey">Routing key (e.g. patient.created).</param>
    /// <param name="eventTypeName">Assembly-qualified or simple type name of the event (for deserialization).</param>
    /// <param name="payloadJson">Serialized event payload (JSON).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task EnqueueAsync(string exchange, string routingKey, string eventTypeName, string payloadJson, CancellationToken cancellationToken = default);
}
