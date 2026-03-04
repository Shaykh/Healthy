using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Durable implementation of <see cref="IProcessedMessageStore"/> using Entity Framework Core.
/// Use this when running multiple consumer instances or when restarts must not reprocess already-handled messages.
/// The DbContext must implement <see cref="IProcessedMessageStoreDbContext"/> and include the processed-message table.
/// </summary>
public sealed class ProcessedMessageStoreEfCore : IProcessedMessageStore
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(24);
    private readonly IServiceProvider _serviceProvider;

    public ProcessedMessageStoreEfCore(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <inheritdoc />
    public bool HasBeenProcessed(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return false;
        using var scope = _serviceProvider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var dbContext = (DbContext)ctx;
        var now = DateTime.UtcNow;
        return ctx.ProcessedIntegrationMessages
            .AsNoTracking()
            .Any((ProcessedIntegrationMessage e) => e.MessageId == messageId && e.ExpiresAtUtc > now);
    }

    /// <inheritdoc />
    public bool TryClaim(string messageId, TimeSpan? ttl = null)
    {
        if (string.IsNullOrEmpty(messageId)) return false;
        var ttlValue = ttl ?? DefaultTtl;
        var now = DateTime.UtcNow;
        var expiresAt = now.Add(ttlValue);

        using var scope = _serviceProvider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var dbContext = (DbContext)ctx;

        try
        {
            ctx.ProcessedIntegrationMessages.Add(new ProcessedIntegrationMessage
            {
                MessageId = messageId,
                ProcessedAtUtc = now,
                ExpiresAtUtc = expiresAt
            });
            dbContext.SaveChanges();
            return true;
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public void RemoveClaim(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        using var scope = _serviceProvider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var dbContext = (DbContext)ctx;

        var row = ctx.ProcessedIntegrationMessages.FirstOrDefault((ProcessedIntegrationMessage e) => e.MessageId == messageId);
        if (row != null)
        {
            ctx.ProcessedIntegrationMessages.Remove(row);
            dbContext.SaveChanges();
        }
    }

    /// <inheritdoc />
    public void MarkProcessed(string messageId, TimeSpan? ttl = null)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        var ttlValue = ttl ?? DefaultTtl;
        var now = DateTime.UtcNow;
        var expiresAt = now.Add(ttlValue);

        using var scope = _serviceProvider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var dbContext = (DbContext)ctx;

        try
        {
            ctx.ProcessedIntegrationMessages.Add(new ProcessedIntegrationMessage
            {
                MessageId = messageId,
                ProcessedAtUtc = now,
                ExpiresAtUtc = expiresAt
            });
            dbContext.SaveChanges();
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            // Already claimed by TryClaim; idempotent success.
        }
    }

    private static bool IsDuplicateKey(DbUpdateException ex)
    {
        // PostgreSQL: 23505 unique_violation; SQL Server: 2627/2601
        var message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("23505") || message.Contains("unique") ||
               message.Contains("2627") || message.Contains("2601") ||
               message.Contains("Duplicate");
    }
}
