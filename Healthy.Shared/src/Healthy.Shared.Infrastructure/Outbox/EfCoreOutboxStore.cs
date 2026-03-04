using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Outbox store using a DbContext that implements IHasOutbox.
/// </summary>
public sealed class EfCoreOutboxStore(IHasOutbox context) : IOutboxStore
{
    public async Task<IReadOnlyList<OutboxMessageRecord>> GetPendingAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        var messages = await context.OutboxMessages
            .AsNoTracking()
            .Where(m => m.ProcessedAtUtc == null)
            .OrderBy(m => m.CreatedAtUtc)
            .Take(batchSize)
            .Select(m => new OutboxMessageRecord(m.Id, m.Exchange, m.RoutingKey, m.PayloadJson))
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
            message.Error = error.Length > 2000 ? error[..2000] : error;
            await ((DbContext)context).SaveChangesAsync(cancellationToken);
        }
    }
}
