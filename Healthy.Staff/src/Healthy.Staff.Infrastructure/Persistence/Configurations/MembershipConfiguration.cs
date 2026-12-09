using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>Table <c>Memberships</c> : multi-établissements (filtre global et RLS créée par la migration).</summary>
internal sealed class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        builder.ToTable("Memberships");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Email).HasMaxLength(320).IsRequired();
        builder.Property(m => m.Roles).HasConversion(StringListConversion.Converter, StringListConversion.Comparer).HasColumnType("jsonb").IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(m => m.TokenHash).HasMaxLength(64);
        builder.Property(m => m.InvitedBy).HasMaxLength(100);
        builder.Ignore(m => m.IsActiveAdmin);
        builder.HasIndex(m => m.EstablishmentId);
        builder.HasIndex(m => m.TokenHash);
        builder.HasIndex(m => new { m.EstablishmentId, m.Email });
        builder.HasIndex(m => m.ProfessionalId);
    }
}
