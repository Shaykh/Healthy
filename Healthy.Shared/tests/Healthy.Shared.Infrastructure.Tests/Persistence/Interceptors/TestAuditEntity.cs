using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Shared.Infrastructure.Tests.Persistence.Interceptors;

/// <summary>
/// Entité minimale pour tester <c>AuditableEntityInterceptor</c> sans dépendance à Appointment.
/// </summary>
internal class TestAuditEntity : Entity
{
    public string Name { get; set; } = string.Empty;
}

internal class TestAuditEntityConfiguration : IEntityTypeConfiguration<TestAuditEntity>
{
    public void Configure(EntityTypeBuilder<TestAuditEntity> builder)
    {
        builder.HasKey(e => e.Id);
    }
}

internal class TestAuditDbContext : DbContext
{
    private readonly SaveChangesInterceptor _interceptor;

    public TestAuditDbContext(DbContextOptions<TestAuditDbContext> options, SaveChangesInterceptor interceptor)
        : base(options)
    {
        _interceptor = interceptor;
    }

    public DbSet<TestAuditEntity> TestEntities => Set<TestAuditEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_interceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TestAuditEntityConfiguration());
    }
}
