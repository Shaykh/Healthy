using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Infrastructure.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    public DbSet<InventoryItemAggregate> Items { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
    }
}
