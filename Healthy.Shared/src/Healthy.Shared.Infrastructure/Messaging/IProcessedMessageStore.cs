namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Stores message identifiers for idempotency. Use <see cref="TryClaim"/> before processing to avoid duplicate side effects across instances.
/// </summary>
public interface IProcessedMessageStore
{
    /// <summary>
    /// Returns true if the message has already been successfully processed (or claimed and completed).
    /// </summary>
    bool HasBeenProcessed(string messageId);

    /// <summary>
    /// Tries to claim the message so only one consumer processes it. Call before running the handler.
    /// Returns true if this instance claimed it (inserted); false if already claimed/processed by this or another instance.
    /// When false, ack the message without processing.
    /// </summary>
    /// <param name="messageId">The message identifier.</param>
    /// <param name="ttl">Optional time-to-live for the idempotency entry.</param>
    /// <returns>True if claimed (proceed to process); false if duplicate (ack without processing).</returns>
    bool TryClaim(string messageId, TimeSpan? ttl = null);

    /// <summary>
    /// Removes the claim so the message can be redelivered and retried. Call when processing fails (before nack).
    /// </summary>
    void RemoveClaim(string messageId);

    /// <summary>
    /// Marks the message as processed (no-op if already claimed). Call after the handler completes successfully, before ack.
    /// </summary>
    /// <param name="messageId">The message identifier (e.g. from AMQP MessageId).</param>
    /// <param name="ttl">Optional time-to-live; after this period the entry may be evicted so the message could be processed again (e.g. 24 hours).</param>
    void MarkProcessed(string messageId, TimeSpan? ttl = null);
}
