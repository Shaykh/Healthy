using System.Text.Json;
using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>Table transverse <c>Professionals</c> (aucune RLS : un professionnel n'appartient pas à un établissement).</summary>
internal sealed class ProfessionalConfiguration : IEntityTypeConfiguration<Professional>
{
    public void Configure(EntityTypeBuilder<Professional> builder)
    {
        builder.ToTable("Professionals", t => t.HasCheckConstraint("CK_Professionals_Gender", "\"Gender\" IN ('female', 'male')"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.KeycloakUserId).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Email).HasMaxLength(320).IsRequired();
        builder.Property(p => p.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(p => p.LastName).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Gender).HasMaxLength(20);
        builder.Property(p => p.Profession).HasMaxLength(100).IsRequired();
        builder.Property(p => p.SpecialtyCodes).HasConversion(StringListConversion.Converter, StringListConversion.Comparer).HasColumnType("jsonb").IsRequired();
        builder.Property(p => p.OrderNumber).HasMaxLength(100);
        builder.Property(p => p.Bio).HasMaxLength(2000);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(p => p.RejectionReason).HasMaxLength(1000);
        builder.Property(p => p.SuspensionReason).HasMaxLength(1000);
        builder.Property(p => p.VerifiedBy).HasMaxLength(100);
        builder.HasIndex(p => p.KeycloakUserId).IsUnique();
        builder.HasIndex(p => p.Email);
        builder.HasIndex(p => new { p.Status, p.SubmittedAt });
    }
}

/// <summary>Conversion JSON d'une liste de chaînes (rôles, codes) vers une colonne <c>jsonb</c>.</summary>
internal static class StringListConversion
{
    public static readonly Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<IReadOnlyList<string>, string> Converter =
        new(v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()));

    public static readonly ValueComparer<IReadOnlyList<string>> Comparer =
        new((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())), v => v.ToList());
}
