using Healthy.Staff.Domain;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for staff.
/// </summary>
public sealed class StaffDbContext(DbContextOptions<StaffDbContext> options) : DbContext(options)
{
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    public DbSet<StaffAggregate> Staff { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Ignore<StaffScheduleEntry>();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StaffDbContext).Assembly);
    }
}
