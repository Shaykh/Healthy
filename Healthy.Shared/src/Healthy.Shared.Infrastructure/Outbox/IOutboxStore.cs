namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Reads and updates the outbox (used by the outbox processor).
/// Implemented per bounded context using the context's DbContext.
/// </summary>
public interface IOutboxStore
{
    Task<IReadOnlyList<OutboxMessageRecord>> GetPendingAsync(int batchSize, CancellationToken cancellationToken = default);
    Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default);
    Task MarkFailedAsync(Guid id, string error, CancellationToken cancellationToken = default);
}
