using Healthy.Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Compliance.Infrastructure.Persistence.Configurations;

/// <summary>Configuration EF Core de <c>consents</c> (D4) : table transverse au patient, RLS par <c>app.patient_id</c> créée par la migration.</summary>
internal sealed class ConsentConfiguration : IEntityTypeConfiguration<Consent>
{
    /// <summary>Nom de l'index unique du consentement actif d'une nature (un seul par patient et nature tant qu'il n'est pas retiré).</summary>
    public const string ActiveIndexName = "ux_consents_active";

    public void Configure(EntityTypeBuilder<Consent> builder)
    {
        builder.ToTable("consents");
        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.DomainEvents);
        builder.Ignore(c => c.IsActive);

        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.PatientId).HasColumnName("patient_id").IsRequired();
        builder.Property(c => c.Kind).HasColumnName("kind").HasMaxLength(64).IsRequired();
        builder.Property(c => c.Version).HasColumnName("version").HasMaxLength(32).IsRequired();
        builder.Property(c => c.GrantedAt).HasColumnName("granted_at").IsRequired();
        builder.Property(c => c.GrantedByPatientId).HasColumnName("granted_by_patient_id").IsRequired();
        builder.Property(c => c.RevokedAt).HasColumnName("revoked_at");
        builder.Property(c => c.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(c => c.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
        builder.Property(c => c.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(c => c.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128);
        builder.Property(c => c.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(c => new { c.PatientId, c.GrantedAt }).HasDatabaseName("ix_consents_patient");
        builder.HasIndex(c => new { c.PatientId, c.Kind }).IsUnique().HasFilter("revoked_at IS NULL").HasDatabaseName(ActiveIndexName);
    }
}
