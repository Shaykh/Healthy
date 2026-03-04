using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for billing (invoices).
/// Implements IHasOutbox for transactional outbox (same DB transaction as business data).
/// </summary>
public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options), IHasOutbox
{
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    public DbSet<InvoiceAggregate> Invoices { get; set; } = null!;
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Exchange).IsRequired().HasMaxLength(256);
            e.Property(x => x.RoutingKey).IsRequired().HasMaxLength(256);
            e.Property(x => x.EventTypeName).IsRequired().HasMaxLength(512);
            e.Property(x => x.PayloadJson).IsRequired();
            e.Property(x => x.CreatedAtUtc).IsRequired();
            e.Property(x => x.Error).HasMaxLength(2000);
        });
    }
}
