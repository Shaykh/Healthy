using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetTopologySuite.Geometries;
using NpgsqlTypes;

namespace Healthy.Directory.Infrastructure.Persistence.Configurations;

/// <summary>
/// Projection de recherche (D3, DAT § 7). <b>Table publique, hors RLS</b> (exception figée par <c>PublicTablesArchitectureTests</c>) : données publiques seulement.
/// <c>Location</c> (géographie) et <c>SearchVector</c> (texte, configuration française) sont des colonnes générées à partir des colonnes lisibles ; le texte indexé est déjà
/// sans accents (<see cref="TextNormalizer"/>), ce qui évite toute fonction SQL non immuable dans une colonne générée.
/// </summary>
internal sealed class SearchEntryConfiguration : IEntityTypeConfiguration<SearchEntry>
{
    /// <summary>Colonne générée de la position (géographie).</summary>
    public const string LocationProperty = "Location";

    /// <summary>Colonne générée du vecteur de recherche.</summary>
    public const string SearchVectorProperty = "SearchVector";

    public void Configure(EntityTypeBuilder<SearchEntry> builder)
    {
        builder.ToTable("SearchEntries");
        builder.HasKey(e => new { e.Kind, e.TargetId, e.SiteId });
        builder.Property(e => e.Kind).HasMaxLength(20).IsRequired();
        builder.Property(e => e.EstablishmentName).HasMaxLength(200).IsRequired();
        builder.Property(e => e.EstablishmentKind).HasMaxLength(50).IsRequired();
        builder.Property(e => e.DisplayName).HasMaxLength(300).IsRequired();
        builder.Property(e => e.NameNormalized).HasMaxLength(300).IsRequired();
        builder.Property(e => e.SearchText).IsRequired();
        builder.Property(e => e.ProfessionCode).HasMaxLength(100);
        builder.Property(e => e.Gender).HasMaxLength(10);
        builder.Property(e => e.CommuneCode).HasMaxLength(100).IsRequired();
        builder.Property(e => e.NeighbourhoodCode).HasMaxLength(100);
        builder.Property(e => e.SiteName).HasMaxLength(200).IsRequired();
        builder.Property(e => e.AddressLine).HasMaxLength(300);
        builder.Property(e => e.Landmark).HasMaxLength(300);
        builder.Property(e => e.OpeningHoursJson).HasColumnType("jsonb");
        builder.Property<Point?>(LocationProperty)
            .HasColumnType("geography(Point,4326)")
            .HasComputedColumnSql(
                "CASE WHEN \"Latitude\" IS NULL OR \"Longitude\" IS NULL THEN NULL ELSE ST_SetSRID(ST_MakePoint(\"Longitude\", \"Latitude\"), 4326)::geography END", stored: true);
        builder.Property<NpgsqlTsVector>(SearchVectorProperty)
            .HasComputedColumnSql("to_tsvector('french', \"SearchText\")", stored: true);

        builder.HasIndex(SearchVectorProperty).HasMethod("gin");
        builder.HasIndex(e => e.NameNormalized).HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(LocationProperty).HasMethod("gist");
        builder.HasIndex(e => e.NextAvailableAt);
        builder.HasIndex(e => e.EstablishmentId);
        builder.HasIndex(e => new { e.Kind, e.TargetId });
        builder.HasIndex(e => e.CommuneCode);
    }
}
