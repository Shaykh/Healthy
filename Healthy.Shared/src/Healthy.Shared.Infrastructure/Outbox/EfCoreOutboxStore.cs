using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Outbox store using a DbContext that implements IHasOutbox.
/// Rows are reserved with a lease (<c>LockedUntilUtc</c>/<c>LockedBy</c>) through an atomic PostgreSQL
/// <c>UPDATE ... FOR UPDATE SKIP LOCKED ... RETURNING</c>, so several instances never publish the same row.
/// </summary>
public sealed class EfCoreOutboxStore(IHasOutbox context) : IOutboxStore
{
    public async Task<IReadOnlyList<OutboxMessageRecord>> ClaimPendingAsync(
        int batchSize, int? maxAttempts, string instanceId, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
    {
        var dbContext = (DbContext)context;
        var entityType = dbContext.Model.FindEntityType(typeof(OutboxMessage))
            ?? throw new InvalidOperationException("OutboxMessage is not part of the DbContext model.");
        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException("OutboxMessage is not mapped to a table.");
        var storeObject = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());

        string Column(string propertyName) =>
            Quote(entityType.FindProperty(propertyName)!.GetColumnName(storeObject)
                ?? throw new InvalidOperationException($"Column of {propertyName} is not mapped."));

        var table = entityType.GetSchema() is { } schema ? $"{Quote(schema)}.{Quote(tableName)}" : Quote(tableName);
        var id = Column(nameof(OutboxMessage.Id));
        var processedAt = Column(nameof(OutboxMessage.ProcessedAtUtc));
        var lockedUntil = Column(nameof(OutboxMessage.LockedUntilUtc));
        var lockedBy = Column(nameof(OutboxMessage.LockedBy));
        var createdAt = Column(nameof(OutboxMessage.CreatedAtUtc));
        var attempts = Column(nameof(OutboxMessage.AttemptCount));

        var attemptFilter = maxAttempts is > 0 ? $"AND {attempts} < {{3}} " : string.Empty;
        var sql =
            $"UPDATE {table} SET {lockedUntil} = now() + ({{0}} * interval '1 second'), {lockedBy} = {{1}} " +
            $"WHERE {id} IN (SELECT {id} FROM {table} " +
            $"WHERE {processedAt} IS NULL AND ({lockedUntil} IS NULL OR {lockedUntil} < now()) {attemptFilter}" +
            $"ORDER BY {createdAt} LIMIT {{2}} FOR UPDATE SKIP LOCKED) RETURNING *";

        object[] parameters = maxAttempts is > 0
            ? [leaseDuration.TotalSeconds, instanceId, batchSize, maxAttempts.Value]
            : [leaseDuration.TotalSeconds, instanceId, batchSize];

        // Non-composable SQL: materialize first (AsNoTracking), then project.
        var claimed = await dbContext.Set<OutboxMessage>()
            .FromSqlRaw(sql, parameters)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return claimed
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new OutboxMessageRecord(m.Id, m.Exchange, m.RoutingKey, m.PayloadJson, m.TraceParent, m.TraceState))
            .ToList();
    }

    public async Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var message = await context.OutboxMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message != null)
        {
            message.ProcessedAtUtc = DateTime.UtcNow;
            message.Error = null;
            message.LockedUntilUtc = null;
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
            message.LockedUntilUtc = null;
            await ((DbContext)context).SaveChangesAsync(cancellationToken);
        }
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}
