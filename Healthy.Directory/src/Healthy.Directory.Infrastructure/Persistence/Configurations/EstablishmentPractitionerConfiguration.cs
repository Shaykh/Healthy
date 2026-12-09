using System.Text.Json;
using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class EstablishmentPractitionerConfiguration : IEntityTypeConfiguration<EstablishmentPractitioner>
{
    public void Configure(EntityTypeBuilder<EstablishmentPractitioner> builder)
    {
        builder.ToTable("EstablishmentPractitioners");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Status).HasMaxLength(30).IsRequired();
        builder.Property(p => p.Roles)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()),
                new ValueComparer<IReadOnlyList<string>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    v => v.ToList()))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Ignore(p => p.IsActivePractitioner);
        builder.HasIndex(p => p.EstablishmentId);
        builder.HasIndex(p => p.ProfessionalId);
    }
}
