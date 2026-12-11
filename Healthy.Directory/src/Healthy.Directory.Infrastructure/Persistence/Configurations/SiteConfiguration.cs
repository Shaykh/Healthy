using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetTopologySuite.Geometries;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

internal sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    /// <summary>Nom de la propriété fantôme qui porte la position géographique (écrite par le dépôt).</summary>
    public const string LocationProperty = "Location";

    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.ToTable("Sites");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.CommuneCode).HasMaxLength(100).IsRequired();
        builder.Property(s => s.NeighbourhoodCode).HasMaxLength(100);
        builder.Property(s => s.AddressLine).HasMaxLength(300);
        builder.Property(s => s.Landmark).HasMaxLength(300);
        builder.Property(s => s.OpeningHoursJson).HasColumnType("jsonb");
        builder.Property<Point?>(LocationProperty).HasColumnType("geography(Point,4326)");
        builder.HasIndex(LocationProperty).HasMethod("gist");
        builder.HasIndex(s => s.EstablishmentId);
        builder.HasIndex(s => s.CommuneCode);
    }
}
