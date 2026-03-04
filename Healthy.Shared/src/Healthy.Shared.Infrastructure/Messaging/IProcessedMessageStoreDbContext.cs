using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Marks a DbContext as having the processed-message idempotency table.
/// Implement this on your bounded-context DbContext and add <see cref="ProcessedIntegrationMessage"/> to enable
/// durable, shared idempotency across consumer restarts and multiple instances.
/// </summary>
public interface IProcessedMessageStoreDbContext
{
    DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; }
}
