using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>Projection des justificatifs (identifiant et genre seulement ; le contenu reste chez Compliance).</summary>
internal sealed class ProfessionalDocumentConfiguration : IEntityTypeConfiguration<ProfessionalDocument>
{
    public void Configure(EntityTypeBuilder<ProfessionalDocument> builder)
    {
        builder.ToTable("ProfessionalDocuments");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Kind).HasMaxLength(50).IsRequired();
        builder.HasIndex(d => d.ProfessionalId);
    }
}
