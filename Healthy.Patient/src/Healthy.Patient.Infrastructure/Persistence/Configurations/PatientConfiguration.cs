using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the Patient aggregate.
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

        builder.HasQueryFilter(p => p.DeletedAt == null);

        builder.HasIndex(p => p.PatientNumber)
            .IsUnique()
            .HasDatabaseName("IX_Patients_PatientNumber");

        builder.HasIndex(p => new { p.LastName, p.FirstName })
            .HasDatabaseName("IX_Patients_LastName_FirstName");
    }
}
