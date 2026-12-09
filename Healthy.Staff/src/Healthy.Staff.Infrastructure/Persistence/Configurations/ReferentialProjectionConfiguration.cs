using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>Projection transverse des professions et spécialités de Directory (RG-010, D15).</summary>
internal sealed class ReferentialProjectionConfiguration : IEntityTypeConfiguration<ReferentialProjection>
{
    public void Configure(EntityTypeBuilder<ReferentialProjection> builder)
    {
        builder.ToTable("ReferentialProjections");
        builder.HasKey(r => new { r.Kind, r.Code });
        builder.Property(r => r.Kind).HasMaxLength(50).IsRequired();
        builder.Property(r => r.Code).HasMaxLength(100).IsRequired();
    }
}
