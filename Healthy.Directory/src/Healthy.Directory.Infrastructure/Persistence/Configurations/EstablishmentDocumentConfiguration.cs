using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class EstablishmentDocumentConfiguration : IEntityTypeConfiguration<EstablishmentDocument>
{
    public void Configure(EntityTypeBuilder<EstablishmentDocument> builder)
    {
        builder.ToTable("EstablishmentDocuments");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Kind).HasMaxLength(100).IsRequired();
        builder.HasIndex(d => d.EstablishmentId);
    }
}
