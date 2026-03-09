using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Outbox store using a DbContext that implements IHasOutbox.
/// </summary>
public sealed class EfCoreOutboxStore(IHasOutbox context) : IOutboxStore
{
    public async Task<IReadOnlyList<OutboxMessageRecord>> GetPendingAsync(int batchSize, int? maxAttempts = null, CancellationToken cancellationToken = default)
    {
        var query = context.OutboxMessages
            .AsNoTracking()
            .Where(m => m.ProcessedAtUtc == null);
        if (maxAttempts.HasValue && maxAttempts.Value > 0)
            query = query.Where(m => m.AttemptCount < maxAttempts.Value);
        var messages = await query
            .OrderBy(m => m.CreatedAtUtc)
            .Take(batchSize)
            .Select(m => new OutboxMessageRecord(m.Id, m.Exchange, m.RoutingKey, m.PayloadJson, m.TraceParent, m.TraceState))
            .ToListAsync(cancellationToken);
        return messages;
    }

    public async Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var message = await context.OutboxMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message != null)
        {
            message.ProcessedAtUtc = DateTime.UtcNow;
            message.Error = null;
            await ((DbContext)context).SaveChangesAsync(cancellationToken);
        }
    }

    public async Task MarkFailedAsync(Guid id, string error, CancellationToken cancellationToken = default)
    {
        var message = await context.OutboxMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message != null)
        {
            message.AttemptCount++;
            message.Error = error.Length > 2000 ? error[..2000] : error;
            await ((DbContext)context).SaveChangesAsync(cancellationToken);
        }
    }
}
