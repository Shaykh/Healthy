using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>
/// Table transverse <c>MembershipLinks</c> (exception documentée à la RLS, it. 12 : identifiants, rôles et statut seulement). Lue par la synchronisation Keycloak,
/// la recherche du support et l'octroi du rôle <c>practitioner</c> ; aucune adresse ni aucun nom.
/// </summary>
internal sealed class MembershipLinkConfiguration : IEntityTypeConfiguration<MembershipLink>
{
    public void Configure(EntityTypeBuilder<MembershipLink> builder)
    {
        builder.ToTable("MembershipLinks");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Roles).HasConversion(StringListConversion.Converter, StringListConversion.Comparer).HasColumnType("jsonb").IsRequired();
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasIndex(l => l.ProfessionalId);
        builder.HasIndex(l => l.LinkedEstablishmentId);
    }
}
