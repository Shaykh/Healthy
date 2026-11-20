using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Infrastructure.Persistence.Configurations;

internal sealed class MedicalRecordConfiguration : IEntityTypeConfiguration<MedicalRecordAggregate>
{
    public void Configure(EntityTypeBuilder<MedicalRecordAggregate> builder)
    {
        builder.ToTable("MedicalRecords");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PatientId).HasColumnName("PatientId").IsRequired();
        builder.Property(r => r.RecordType).HasColumnName("RecordType").HasMaxLength(50).IsRequired();
        builder.Property(r => r.Title).HasColumnName("Title").HasMaxLength(500).IsRequired();
        builder.Property(r => r.Content).HasColumnName("Content").HasMaxLength(10000).IsRequired();
        builder.Property(r => r.RecordDate).HasColumnName("RecordDate").IsRequired();

        builder.Property(r => r.CreatedAt).HasColumnName("CreatedAt").IsRequired();
        builder.Property(r => r.CreatedBy).HasColumnName("CreatedBy").HasMaxLength(255).IsRequired(false);
        builder.Property(r => r.UpdatedAt).HasColumnName("UpdatedAt").IsRequired();
        builder.Property(r => r.UpdatedBy).HasColumnName("UpdatedBy").HasMaxLength(255).IsRequired(false);
        builder.Property(r => r.DeletedAt).HasColumnName("DeletedAt").IsRequired(false);

        builder.HasQueryFilter(r => r.DeletedAt == null);

        builder.HasIndex(r => r.PatientId).HasDatabaseName("IX_MedicalRecords_PatientId");
        builder.HasIndex(r => new { r.PatientId, r.RecordType }).HasDatabaseName("IX_MedicalRecords_PatientId_RecordType");

        // Un seul dossier « Registration » par patient (clé métier d'idempotence, 2.1 et 2.2).
        // Index nommé : sans nom, EF réutiliserait l'index « PatientId » existant et se contenterait de le renommer.
        builder.HasIndex(r => r.PatientId, "IX_MedicalRecords_PatientId_Registration_Unique")
            .IsUnique()
            .HasDatabaseName("IX_MedicalRecords_PatientId_Registration_Unique")
            .HasFilter("\"RecordType\" = 'Registration'");
    }
}
