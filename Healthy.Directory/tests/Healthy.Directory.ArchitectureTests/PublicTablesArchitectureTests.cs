using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Directory.ArchitectureTests;

/// <summary>
/// Exception « tables publiques sans RLS » de la projection de recherche (itération 14, D3, risque « table publique sans RLS ») : la liste des entités du modèle qui ne
/// portent ni le marqueur <see cref="IEstablishmentScoped"/> ni la politique par établissement est <b>figée</b>. Ajouter une table à cette liste est une décision explicite
/// (donnée publique seulement, revue du schéma) ; une table qui contient un établissement ou un patient doit porter le marqueur et la politique RLS.
/// </summary>
public sealed class PublicTablesArchitectureTests
{
    /// <summary>Entités sans marqueur d'établissement : référentiels et états transverses (itération 12), infrastructure de messagerie, établissement (RLS sur sa colonne <c>Id</c>) et projections publiques de l'itération 14.</summary>
    private static readonly string[] ExpectedEntitiesWithoutScope =
    [
        "CoverageCatalogState",
        "Establishment",
        "OutboxMessage",
        "PractitionerAvailability",
        "PractitionerProfile",
        "ProcessedIntegrationMessage",
        "ProfessionalState",
        "PublicAct",
        "ReferentialEntry",
        "SearchEntry"
    ];

    /// <summary>Projections publiques de l'itération 14 : données publiques seulement.</summary>
    private static readonly string[] PublicProjections = ["SearchEntry", "PublicAct", "PractitionerProfile", "PractitionerAvailability", "CoverageCatalogState"];

    /// <summary>Noms de propriété interdits dans une table publique : aucun contact, aucune donnée de santé.</summary>
    private static readonly string[] ForbiddenFragments = ["Phone", "Email", "Birth", "Health", "Diagnos", "Patient", "Password", "Token", "Secret"];

    private static IReadOnlyList<Microsoft.EntityFrameworkCore.Metadata.IEntityType> EntityTypes()
    {
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x", npgsql => npgsql.UseNetTopologySuite())
            .Options;
        using var context = new DirectoryDbContext(options);
        return context.Model.GetEntityTypes().ToList();
    }

    [Fact]
    public void Given_DirectoryModel_When_ListingEntitiesWithoutEstablishmentScope_Then_TheListIsTheFrozenOne()
    {
        var withoutScope = EntityTypes()
            .Where(type => !typeof(IEstablishmentScoped).IsAssignableFrom(type.ClrType))
            .Select(type => type.ClrType.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        withoutScope.ShouldBe(ExpectedEntitiesWithoutScope);
    }

    [Fact]
    public void Given_PublicProjections_When_ReadingTheirColumns_Then_NoContactNorHealthDataIsStored()
    {
        var offenders = EntityTypes()
            .Where(type => PublicProjections.Contains(type.ClrType.Name))
            .SelectMany(type => type.GetProperties().Select(property => (Entity: type.ClrType.Name, property.Name)))
            .Where(column => ForbiddenFragments.Any(fragment => column.Name.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            .Select(column => $"{column.Entity}.{column.Name}")
            .ToList();

        offenders.ShouldBeEmpty();
    }

    /// <summary>Colonnes exactes des projections publiques (comme <c>DirectoryListing</c> côté Patient) : toute colonne ajoutée est une décision explicite, revue comme donnée publique (REV-14-006).</summary>
    private static readonly Dictionary<string, string[]> ExpectedPublicColumns = new()
    {
        ["SearchEntry"] = ["AcceptsCmu", "AddressLine", "CommuneCode", "DisplayName", "EstablishmentId", "EstablishmentKind", "EstablishmentName", "FeeMinXof", "Gender", "Kind", "Landmark", "Latitude", "Location", "Longitude", "Modes", "NameNormalized", "NeighbourhoodCode", "NextAvailableAt", "OpeningHoursJson", "PaymentMeans", "ProfessionCode", "Published", "SearchText", "SearchVector", "SiteId", "SiteName", "SpecialtyCodes", "SponsoredUntil", "TargetId", "UpdatedAt", "Verified"],
        ["PublicAct"] = ["ActId", "CmuCovered", "Deleted", "DepositXof", "DurationMinutes", "EstablishmentId", "FeeXof", "Label", "OnlineBooking", "ProfessionalId", "UpdatedAt"],
        ["PractitionerProfile"] = ["Bio", "DisplayName", "Gender", "Profession", "ProfessionalId", "SpecialtyCodes", "UpdatedAt"],
        ["PractitionerAvailability"] = ["NextAvailableAt", "ProfessionalId", "SiteId", "UpdatedAt"],
        ["CoverageCatalogState"] = ["ConventionedEstablishmentIds", "Id", "ImportedAt", "VersionId"]
    };

    [Fact]
    public void Given_PublicProjections_When_ReadingTheirColumns_Then_TheColumnsAreTheFrozenOnes()
    {
        var actual = EntityTypes()
            .Where(type => PublicProjections.Contains(type.ClrType.Name))
            .ToDictionary(type => type.ClrType.Name, type => type.GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());

        actual.Keys.Order(StringComparer.Ordinal).ShouldBe(ExpectedPublicColumns.Keys.Order(StringComparer.Ordinal));
        foreach (var (entity, columns) in ExpectedPublicColumns)
            actual[entity].ShouldBe(columns.Order(StringComparer.Ordinal).ToArray(), customMessage: $"The columns of the public table {entity} are frozen; adding one needs a documented review.");
    }
}
