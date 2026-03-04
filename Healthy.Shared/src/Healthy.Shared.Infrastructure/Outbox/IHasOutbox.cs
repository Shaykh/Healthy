using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Marks a DbContext as having an outbox table. Used by OutboxWriter and outbox processor.
/// </summary>
public interface IHasOutbox
{
    DbSet<OutboxMessage> OutboxMessages { get; }
}
