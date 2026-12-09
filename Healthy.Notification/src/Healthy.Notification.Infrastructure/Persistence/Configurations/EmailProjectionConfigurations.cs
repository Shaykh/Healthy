using Healthy.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Notification.Infrastructure.Persistence.Configurations;

internal sealed class ProfessionalContactConfiguration : IEntityTypeConfiguration<ProfessionalContact>
{
    public void Configure(EntityTypeBuilder<ProfessionalContact> builder)
    {
        builder.ToTable("ProfessionalContacts");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Email).HasMaxLength(320).IsRequired();
        builder.Property(c => c.FirstName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(200).IsRequired();
    }
}

internal sealed class EstablishmentAdminConfiguration : IEntityTypeConfiguration<EstablishmentAdmin>
{
    public void Configure(EntityTypeBuilder<EstablishmentAdmin> builder)
    {
        builder.ToTable("EstablishmentAdmins");
        builder.HasKey(a => a.Id);
        builder.HasIndex(a => a.EstablishmentId);
    }
}

internal sealed class EmailDeliveryConfiguration : IEntityTypeConfiguration<EmailDelivery>
{
    public void Configure(EntityTypeBuilder<EmailDelivery> builder)
    {
        builder.ToTable("EmailDeliveries");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Template).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Recipient).HasMaxLength(100).IsRequired();
        builder.HasIndex(d => new { d.SourceEventId, d.Template, d.Recipient }).IsUnique();
    }
}
