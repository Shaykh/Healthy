namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Entity for durable idempotency: records message identifiers that have been successfully processed.
/// Add this set to a DbContext that implements <see cref="IProcessedMessageStoreDbContext"/> so that
/// duplicate deliveries (same MessageId) are deduplicated across restarts and consumer instances.
/// </summary>
public sealed class ProcessedIntegrationMessage
{
    /// <summary>
    /// Stable message identifier (AMQP MessageId or body-hash fallback). Primary key.
    /// </summary>
    public string MessageId { get; set; } = null!;

    /// <summary>
    /// When the message was marked processed (UTC).
    /// </summary>
    public DateTime ProcessedAtUtc { get; set; }

    /// <summary>
    /// When this idempotency record may be evicted (UTC). After this time the message could be processed again.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }
}
