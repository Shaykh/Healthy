using Healthy.Patient.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration EF Core de l'agrégat patient.
/// </summary>
internal sealed class PatientConfiguration : IEntityTypeConfiguration<PatientAggregate>
{
    public void Configure(EntityTypeBuilder<PatientAggregate> builder)
    {
        builder.ToTable("Patients");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.PatientNumber)
            .HasColumnName("PatientNumber")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(p => p.FirstName)
            .HasColumnName("FirstName")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.LastName)
            .HasColumnName("LastName")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.DateOfBirth)
            .HasColumnName("DateOfBirth")
            .IsRequired();

        builder.Property(p => p.Email)
            .HasColumnName("Email")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(p => p.PhoneNumber)
            .HasColumnName("PhoneNumber")
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(p => p.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        builder.Property(p => p.CreatedBy)
            .HasColumnName("CreatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(p => p.UpdatedAt)
            .HasColumnName("UpdatedAt")
            .IsRequired();

        builder.Property(p => p.UpdatedBy)
            .HasColumnName("UpdatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(p => p.DeletedAt)
            .HasColumnName("DeletedAt")
            .IsRequired(false);

        builder.Property(p => p.LastActivityDate)
            .HasColumnName("LastActivityDate")
            .IsRequired();

        builder.Property(p => p.Gender).HasColumnName("Gender").HasMaxLength(20).IsRequired(false);
        builder.Property(p => p.Address).HasColumnName("Address").HasMaxLength(500).IsRequired(false);
        builder.Property(p => p.CommuneCode).HasColumnName("CommuneCode").HasMaxLength(50).IsRequired(false);
        builder.Property(p => p.EmergencyContactName).HasColumnName("EmergencyContactName").HasMaxLength(200).IsRequired(false);
        builder.Property(p => p.EmergencyContactPhone).HasColumnName("EmergencyContactPhone").HasMaxLength(50).IsRequired(false);
        builder.Property(p => p.KeycloakUserId).HasColumnName("KeycloakUserId").HasMaxLength(100).IsRequired(false);
        builder.Property(p => p.Status).HasColumnName("Status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(PatientStatus.Active).IsRequired();
        builder.Property(p => p.DeletionRequestedAt).HasColumnName("DeletionRequestedAt").IsRequired(false);
        builder.Property(p => p.DeletionEffectiveAt).HasColumnName("DeletionEffectiveAt").IsRequired(false);
        builder.Property(p => p.DeletionCancelledAt).HasColumnName("DeletionCancelledAt").IsRequired(false);

        builder.HasQueryFilter(p => p.DeletedAt == null);

        // D6 : un compte d'identité n'est lié qu'à un patient ; le téléphone est unique parmi les comptes non supprimés, actifs ou en attente de suppression (RG-001, REV-13-005).
        builder.HasIndex(p => p.KeycloakUserId)
            .IsUnique()
            .HasFilter("\"KeycloakUserId\" IS NOT NULL")
            .HasDatabaseName("IX_Patients_KeycloakUserId");

        builder.HasIndex(p => p.PhoneNumber)
            .IsUnique()
            .HasFilter("\"KeycloakUserId\" IS NOT NULL AND \"Status\" <> 'Deleted'")
            .HasDatabaseName("IX_Patients_PhoneNumber_ActiveAccounts");

        builder.HasIndex(p => new { p.Status, p.DeletionEffectiveAt })
            .HasDatabaseName("IX_Patients_Status_DeletionEffectiveAt");

        builder.HasIndex(p => p.PatientNumber)
            .IsUnique()
            .HasDatabaseName("IX_Patients_PatientNumber");

        builder.HasIndex(p => new { p.LastName, p.FirstName })
            .HasDatabaseName("IX_Patients_LastName_FirstName");
    }
}
