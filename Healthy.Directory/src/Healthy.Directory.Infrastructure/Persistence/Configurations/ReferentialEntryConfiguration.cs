using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class ReferentialEntryConfiguration : IEntityTypeConfiguration<ReferentialEntry>
{
    public void Configure(EntityTypeBuilder<ReferentialEntry> builder)
    {
        builder.ToTable("ReferentialEntries");
        builder.HasKey(r => new { r.Kind, r.Code });
        builder.Property(r => r.Kind).HasMaxLength(50).IsRequired();
        builder.Property(r => r.Code).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Label).HasMaxLength(200).IsRequired();
        builder.Property(r => r.ParentCode).HasMaxLength(100);
    }
}
