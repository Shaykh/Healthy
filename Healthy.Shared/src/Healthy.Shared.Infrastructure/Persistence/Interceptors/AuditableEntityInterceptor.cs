using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Healthy.Shared.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Intercepteur EF Core qui renseigne automatiquement les propriétés d'audit des entités.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    /// <summary>Renseigne les propriétés d'audit des entités ajoutées ou modifiées (hors entités supprimées logiquement) avant l'enregistrement.</summary>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        UpdateAuditProperties(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    /// <summary>Renseigne les propriétés d'audit des entités ajoutées ou modifiées (hors entités supprimées logiquement) avant l'enregistrement.</summary>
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
