using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>Mapping EF Core de la projection <c>guardianships</c> ; la migration du service crée la table (une table par service, D5).</summary>
public static class GuardianshipModelBuilderExtensions
{
    /// <summary>Nom de la table.</summary>
    public const string TableName = "guardianships";

    /// <summary>Ajoute le mapping de <see cref="GuardianshipEntry"/> au modèle du service.</summary>
    /// <param name="modelBuilder">Constructeur de modèle.</param>
    public static ModelBuilder ConfigureGuardianships(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GuardianshipEntry>(e =>
        {
            e.ToTable(TableName);
            e.HasKey(x => new { x.DependentPatientId, x.GuardianPatientId });
            e.Property(x => x.DependentPatientId).HasColumnName("dependent_patient_id");
            e.Property(x => x.GuardianPatientId).HasColumnName("guardian_patient_id");
            e.Property(x => x.GuardianKind).HasColumnName("guardian_kind").HasMaxLength(32).IsRequired();
            e.Property(x => x.Relationship).HasColumnName("relationship").HasMaxLength(64);
            e.Property(x => x.RemovedAt).HasColumnName("removed_at");
            e.Property(x => x.LastEventAt).HasColumnName("last_event_at").IsRequired();
            e.HasIndex(x => x.GuardianPatientId).HasDatabaseName("ix_guardianships_guardian");
        });
        return modelBuilder;
    }
}
