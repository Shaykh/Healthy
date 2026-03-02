using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for notifications.
/// </summary>
public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    public DbSet<NotificationEntity> Notifications { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationDbContext).Assembly);
    }
}
