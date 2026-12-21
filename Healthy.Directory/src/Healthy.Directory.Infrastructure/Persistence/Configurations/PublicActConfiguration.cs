using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

/// <summary>Actes publiés (D4) : données publiques, hors RLS.</summary>
internal sealed class PublicActConfiguration : IEntityTypeConfiguration<PublicAct>
{
    public void Configure(EntityTypeBuilder<PublicAct> builder)
    {
        builder.ToTable("PublicActs");
        builder.HasKey(a => a.ActId);
        builder.Property(a => a.ActId).ValueGeneratedNever();
        builder.Property(a => a.Label).HasMaxLength(200).IsRequired();
        builder.HasIndex(a => a.ProfessionalId);
        builder.HasIndex(a => a.EstablishmentId);
    }
}
