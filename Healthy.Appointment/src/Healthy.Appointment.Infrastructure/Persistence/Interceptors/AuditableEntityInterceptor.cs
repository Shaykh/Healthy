using Healthy.Appointment.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Healthy.Appointment.Infrastructure.Persistence.Interceptors;

/// <summary>
/// EF Core interceptor that automatically sets audit properties on entities.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        UpdateAuditProperties(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        UpdateAuditProperties(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void UpdateAuditProperties(DbContext? context)
    {
        if (context == null)
            return;

        var entries = context.ChangeTracker.Entries<Entity>();

        foreach (var entry in entries)
        {
            // Skip soft-deleted entities from audit updates
            if (entry.Entity.DeletedAt.HasValue)
                continue;

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.SetCreated();
                    break;

                case EntityState.Modified:
                    entry.Entity.SetUpdated();
                    break;
            }
        }
    }
}
