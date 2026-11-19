namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Reads and updates the outbox (used by the outbox processor).
/// Implemented per bounded context using the context's DbContext.
/// </summary>
public interface IOutboxStore
{
    /// <summary>
    /// Atomically reserves (lease) up to <paramref name="batchSize"/> pending messages for <paramref name="instanceId"/> and returns them.
    /// A message is claimable when it is unprocessed and its lease is free or expired; rows reserved by another instance are skipped.
    /// </summary>
    /// <param name="batchSize">Maximum number of messages to reserve.</param>
    /// <param name="maxAttempts">When set, only messages with AttemptCount &lt; maxAttempts are returned. When null, all unprocessed messages are retried.</param>
    /// <param name="instanceId">Identifier of the reserving processor instance (stored in <c>LockedBy</c>).</param>
    /// <param name="leaseDuration">Lease duration; after it elapses, another instance may claim the rows again.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<OutboxMessageRecord>> ClaimPendingAsync(int batchSize, int? maxAttempts, string instanceId, TimeSpan leaseDuration, CancellationToken cancellationToken = default);
    Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default);
    Task MarkFailedAsync(Guid id, string error, CancellationToken cancellationToken = default);
}
