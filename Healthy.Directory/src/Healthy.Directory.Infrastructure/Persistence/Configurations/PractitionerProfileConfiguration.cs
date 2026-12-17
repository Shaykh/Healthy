using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

/// <summary>Profils publics des praticiens (D4) : table transverse et publique, hors RLS.</summary>
internal sealed class PractitionerProfileConfiguration : IEntityTypeConfiguration<PractitionerProfile>
{
    public void Configure(EntityTypeBuilder<PractitionerProfile> builder)
    {
        builder.ToTable("PractitionerProfiles");
        builder.HasKey(p => p.ProfessionalId);
        builder.Property(p => p.ProfessionalId).ValueGeneratedNever();
        builder.Property(p => p.DisplayName).HasMaxLength(300).IsRequired();
        builder.Property(p => p.Gender).HasMaxLength(10);
        builder.Property(p => p.Profession).HasMaxLength(100);
    }
}
