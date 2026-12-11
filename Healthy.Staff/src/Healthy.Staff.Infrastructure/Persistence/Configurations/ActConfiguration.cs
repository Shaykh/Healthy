using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>Table <c>Acts</c> : multi-établissements (filtre global et RLS créée par la migration).</summary>
internal sealed class ActConfiguration : IEntityTypeConfiguration<Act>
{
    public void Configure(EntityTypeBuilder<Act> builder)
    {
        builder.ToTable("Acts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Label).HasMaxLength(200).IsRequired();
        builder.HasIndex(a => a.EstablishmentId);
        builder.HasIndex(a => new { a.EstablishmentId, a.ProfessionalId });
    }
}
