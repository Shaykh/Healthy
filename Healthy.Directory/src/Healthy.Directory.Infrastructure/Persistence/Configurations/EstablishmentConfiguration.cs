using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class EstablishmentConfiguration : IEntityTypeConfiguration<Establishment>
{
    public void Configure(EntityTypeBuilder<Establishment> builder)
    {
        builder.ToTable("Establishments");
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);
        builder.Property(e => e.Name).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Kind).HasMaxLength(50).IsRequired();
        builder.Property(e => e.LegalId).HasMaxLength(100);
        builder.Property(e => e.Phone).HasMaxLength(50);
        builder.Property(e => e.Status).HasConversion(s => s.ToCode(), c => EstablishmentStatusCodes.Parse(c)).HasMaxLength(30).IsRequired();
        builder.Property(e => e.RejectionReason).HasMaxLength(2000);
        builder.Property(e => e.SuspensionReason).HasMaxLength(2000);
        builder.Property(e => e.CreatedByKeycloakUserId).HasMaxLength(100).IsRequired();
        builder.HasIndex(e => e.Status);
    }
}

/// <summary>Lecture d'un code de statut stocké (l'écriture passe par <c>ToCode</c>).</summary>
internal static class EstablishmentStatusCodes
{
    public static EstablishmentStatus Parse(string code) =>
        Enum.GetValues<EstablishmentStatus>().Single(status => status.ToCode() == code);
}
