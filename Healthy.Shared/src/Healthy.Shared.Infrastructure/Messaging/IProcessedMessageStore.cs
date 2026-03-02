namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Stores message identifiers that have been successfully processed for idempotency.
/// Duplicate deliveries (same MessageId) will be acknowledged without reprocessing.
/// </summary>
public interface IProcessedMessageStore
{
    /// <summary>
    /// Returns true if the message has already been successfully processed.
    /// </summary>
    bool HasBeenProcessed(string messageId);

    /// <summary>
    /// Marks the message as processed. Call after the handler completes successfully, before ack.
    /// </summary>
    /// <param name="messageId">The message identifier (e.g. from AMQP MessageId).</param>
    /// <param name="ttl">Optional time-to-live; after this period the entry may be evicted so the message could be processed again (e.g. 24 hours).</param>
    void MarkProcessed(string messageId, TimeSpan? ttl = null);
}
