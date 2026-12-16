using Healthy.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Notification.Infrastructure.Persistence.Configurations;

internal sealed class PatientContactConfiguration : IEntityTypeConfiguration<PatientContact>
{
    public void Configure(EntityTypeBuilder<PatientContact> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Phone).HasMaxLength(20).IsRequired();
        // Pierre tombale (REV-13-003) : une ligne purgée ne porte jamais de numéro.
        builder.ToTable("PatientContacts", t => t.HasCheckConstraint("CK_PatientContacts_PurgedHasNoPhone", "\"DeletedAt\" IS NULL OR \"Phone\" = ''"));
    }
}

internal sealed class SmsLogConfiguration : IEntityTypeConfiguration<SmsLog>
{
    public void Configure(EntityTypeBuilder<SmsLog> builder)
    {
        builder.ToTable("SmsLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Template).HasMaxLength(100).IsRequired();
        builder.Property(l => l.Recipient).HasMaxLength(100).IsRequired();
        builder.Property(l => l.MaskedPhone).HasMaxLength(20).IsRequired();
        builder.Property(l => l.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(l => new { l.SourceEventId, l.Template, l.Recipient }).IsUnique();
        builder.HasIndex(l => l.PatientId);
    }
}
