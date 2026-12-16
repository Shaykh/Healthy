using Healthy.Patient.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Patient.Infrastructure.Persistence.Configurations;

/// <summary>Configuration EF Core des couvertures déclarées (D6) ; table sous RLS par <c>app.patient_id</c>.</summary>
internal sealed class CoverageConfiguration : IEntityTypeConfiguration<Coverage>
{
    public void Configure(EntityTypeBuilder<Coverage> builder)
    {
        builder.ToTable("Coverages");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.PatientId).IsRequired();
        builder.Property(c => c.Kind).HasMaxLength(20).IsRequired();
        builder.Property(c => c.Number).HasMaxLength(100).IsRequired();
        builder.Property(c => c.InsurerCode).HasMaxLength(50);
        builder.Property(c => c.ValidTo);
        builder.Ignore(c => c.Verified);
        builder.HasIndex(c => c.PatientId).HasDatabaseName("IX_Coverages_PatientId");
    }
}

/// <summary>Configuration EF Core des liens de responsabilité (D6) ; table sous RLS (responsable, personne ou co-responsable).</summary>
internal sealed class DependencyConfiguration : IEntityTypeConfiguration<Dependency>
{
    public void Configure(EntityTypeBuilder<Dependency> builder)
    {
        builder.ToTable("Dependencies");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.GuardianPatientId).IsRequired();
        builder.Property(d => d.DependentPatientId).IsRequired();
        builder.Property(d => d.Relationship).HasMaxLength(100).IsRequired();
        builder.Property(d => d.LegalRepresentative).IsRequired();
        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Ignore(d => d.GuardianKind);
        builder.HasIndex(d => new { d.GuardianPatientId, d.DependentPatientId }).IsUnique().HasDatabaseName("IX_Dependencies_Guardian_Dependent");
        builder.HasIndex(d => d.DependentPatientId).HasDatabaseName("IX_Dependencies_DependentPatientId");
    }
}

/// <summary>Configuration EF Core des demandes de suppression (D10) ; table sous RLS par <c>app.patient_id</c>.</summary>
internal sealed class DeletionRequestConfiguration : IEntityTypeConfiguration<DeletionRequest>
{
    public void Configure(EntityTypeBuilder<DeletionRequest> builder)
    {
        builder.ToTable("DeletionRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.PatientId).IsRequired();
        builder.Property(r => r.KeycloakUserId).HasMaxLength(100);
        builder.Property(r => r.RequestedAt).IsRequired();
        builder.Property(r => r.EffectiveAt).IsRequired();
        builder.Property(r => r.CancelledAt);
        builder.Property(r => r.ExecutedAt);
        builder.HasIndex(r => r.PatientId).HasDatabaseName("IX_DeletionRequests_PatientId");
    }
}
