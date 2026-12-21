using Healthy.Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration EF Core de <c>coverage_catalog_versions</c> et de ses lignes (D9) : données publiques et d'administration, ni RLS d'établissement ni de patient
/// (la lecture est anonyme). Versions en ajout seul ; la migration retire <c>UPDATE</c> et <c>DELETE</c> au rôle applicatif.
/// </summary>
internal sealed class CoverageCatalogVersionConfiguration : IEntityTypeConfiguration<CoverageCatalogVersion>
{
    public void Configure(EntityTypeBuilder<CoverageCatalogVersion> builder)
    {
        builder.ToTable("coverage_catalog_versions");
        builder.HasKey(v => v.Id);
        builder.Ignore(v => v.DomainEvents);

        builder.Property(v => v.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(v => v.Source).HasColumnName("source").HasMaxLength(CoverageCatalogVersion.MaxSourceLength).IsRequired();
        builder.Property(v => v.ReferenceDate).HasColumnName("reference_date").IsRequired();
        builder.Property(v => v.ImportedAt).HasColumnName("imported_at").IsRequired();
        builder.Property(v => v.ImportedBy).HasColumnName("imported_by").HasMaxLength(128).IsRequired();
        builder.Property(v => v.ConventionedEstablishmentIds).HasColumnName("conventioned_establishment_ids").HasColumnType("uuid[]").IsRequired();
        builder.Property(v => v.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(v => v.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
        builder.Property(v => v.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(v => v.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128);
        builder.Property(v => v.DeletedAt).HasColumnName("deleted_at");

        builder.OwnsMany(v => v.CoveredServices, services =>
        {
            services.ToTable("coverage_catalog_services");
            services.WithOwner().HasForeignKey("version_id");
            services.HasKey("version_id", nameof(CoveredService.Code));
            services.Property(s => s.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            services.Property(s => s.Label).HasColumnName("label").HasMaxLength(200).IsRequired();
            services.Property(s => s.PatientShareRate).HasColumnName("patient_share_rate").HasPrecision(5, 4).IsRequired();
        });

        builder.HasIndex(v => v.ImportedAt).HasDatabaseName("ix_coverage_catalog_versions_imported_at");
    }
}
