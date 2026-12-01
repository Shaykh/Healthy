using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Magasin d'outbox s'appuyant sur un DbContext qui implémente <c>IHasOutbox</c>.
/// Les lignes sont réservées par un bail (<c>LockedUntilUtc</c>/<c>LockedBy</c>) au moyen d'un
/// <c>UPDATE ... FOR UPDATE SKIP LOCKED ... RETURNING</c> PostgreSQL atomique : plusieurs instances ne publient donc jamais la même ligne.
/// Les écritures de fin de traitement sont conditionnées à la propriété du bail (<c>LockedBy</c>).
/// </summary>
public sealed class EfCoreOutboxStore(IHasOutbox context) : IOutboxStore
{
    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task MarkProcessedAsync(Guid id, string instanceId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        // Inconditionnel (la publication a eu lieu), mais le bail n'est libéré que s'il appartient encore à cette instance.
        await context.OutboxMessages
            .Where(m => m.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(m => m.ProcessedAtUtc, now)
                    .SetProperty(m => m.Error, (string?)null)
                    .SetProperty(m => m.LockedUntilUtc, m => m.LockedBy == instanceId ? null : m.LockedUntilUtc),
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task MarkFailedAsync(Guid id, string instanceId, string error, CancellationToken cancellationToken = default)
    {
        var truncated = error.Length > 2000 ? error[..2000] : error;
        // Conditionné à la propriété du bail : une instance qui a perdu son bail ne doit ni effacer celui d'une autre
        // ni écrire une erreur sur une ligne déjà traitée.
        await context.OutboxMessages
            .Where(m => m.Id == id && m.LockedBy == instanceId && m.ProcessedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(m => m.AttemptCount, m => m.AttemptCount + 1)
                    .SetProperty(m => m.Error, truncated)
                    .SetProperty(m => m.LockedUntilUtc, (DateTime?)null),
                cancellationToken);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}
