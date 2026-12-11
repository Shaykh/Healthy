using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class ProfessionalStateConfiguration : IEntityTypeConfiguration<ProfessionalState>
{
    public void Configure(EntityTypeBuilder<ProfessionalState> builder)
    {
        builder.ToTable("ProfessionalStates");
        builder.HasKey(p => p.ProfessionalId);
        builder.Ignore(p => p.IsVerified);
        builder.Property(p => p.Status).HasMaxLength(30).IsRequired();
    }
}
