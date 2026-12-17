using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

/// <summary>Établissements conventionnés du catalogue CMU en vigueur (D9) : une seule ligne, identifiants seulement, hors RLS.</summary>
internal sealed class CoverageCatalogStateConfiguration : IEntityTypeConfiguration<CoverageCatalogState>
{
    public void Configure(EntityTypeBuilder<CoverageCatalogState> builder)
    {
        builder.ToTable("CoverageCatalogStates");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.ToTable(t => t.HasCheckConstraint("CK_CoverageCatalogStates_Singleton", "\"Id\" = 1"));
    }
}
