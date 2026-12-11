using System.Text.Json;
using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class EstablishmentSettingsConfiguration : IEntityTypeConfiguration<EstablishmentSettings>
{
    public void Configure(EntityTypeBuilder<EstablishmentSettings> builder)
    {
        builder.ToTable("EstablishmentSettings");
        builder.HasKey(s => s.Id);
        builder.HasIndex(s => new { s.EstablishmentId, s.Version }).IsUnique();
        builder.Property(s => s.ChangedBy).HasMaxLength(100);
        builder.Property(s => s.Reminders)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()),
                new ValueComparer<IReadOnlyList<string>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    v => v.ToList()))
            .HasColumnType("jsonb")
            .IsRequired();
    }
}
