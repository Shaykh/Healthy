using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// DbContext de test portant les tables d'outbox et d'idempotence. Il n'a pas de migrations :
/// le schéma est créé par <c>EnsureCreatedAsync()</c>.
/// </summary>
public sealed class TestMessagingDbContext(DbContextOptions<TestMessagingDbContext> options)
    : DbContext(options), IHasOutbox, IProcessedMessageStoreDbContext
{
    /// <inheritdoc />
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <inheritdoc />
    public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages => Set<ProcessedIntegrationMessage>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<ProcessedIntegrationMessage>(entity =>
        {
            entity.ToTable("ProcessedIntegrationMessages");
            entity.HasKey(e => e.MessageId);
        });
    }
}
