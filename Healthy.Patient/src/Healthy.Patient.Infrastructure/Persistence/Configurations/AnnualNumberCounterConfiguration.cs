using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Patient.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration EF Core de la table du compteur annuel de numéros (D21).
/// </summary>
internal sealed class AnnualNumberCounterConfiguration : IEntityTypeConfiguration<AnnualNumberCounter>
{
    public void Configure(EntityTypeBuilder<AnnualNumberCounter> builder)
    {
        builder.ToTable("AnnualNumberCounters");

        builder.HasKey(c => c.Year);

        builder.Property(c => c.Year)
            .HasColumnName("Year")
            .ValueGeneratedNever();

        builder.Property(c => c.LastValue)
            .HasColumnName("LastValue")
            .IsRequired();
    }
}
