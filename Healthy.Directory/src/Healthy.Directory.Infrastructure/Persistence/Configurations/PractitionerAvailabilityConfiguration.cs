using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

/// <summary>Prochaines disponibilités par praticien et site (D1) : identifiants et une date, hors RLS.</summary>
internal sealed class PractitionerAvailabilityConfiguration : IEntityTypeConfiguration<PractitionerAvailability>
{
    public void Configure(EntityTypeBuilder<PractitionerAvailability> builder)
    {
        builder.ToTable("PractitionerAvailabilities");
        builder.HasKey(a => new { a.ProfessionalId, a.SiteId });
    }
}
