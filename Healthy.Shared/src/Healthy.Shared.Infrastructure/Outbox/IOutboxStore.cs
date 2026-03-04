namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Reads and updates the outbox (used by the outbox processor).
/// Implemented per bounded context using the context's DbContext.
/// </summary>
public interface IOutboxStore
{
    /// <param name="maxAttempts">When set, only messages with AttemptCount &lt; maxAttempts are returned. When null, all unprocessed messages are retried.</param>
    Task<IReadOnlyList<OutboxMessageRecord>> GetPendingAsync(int batchSize, int? maxAttempts = null, CancellationToken cancellationToken = default);
    Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default);
    Task MarkFailedAsync(Guid id, string error, CancellationToken cancellationToken = default);
}
