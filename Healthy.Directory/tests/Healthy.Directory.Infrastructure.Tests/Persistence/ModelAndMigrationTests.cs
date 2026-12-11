using System.Text.Json;
using Healthy.Directory.Domain;
using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Directory.Infrastructure.Persistence.Migrations;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Moq;
using Shouldly;

namespace Healthy.Directory.Infrastructure.Tests.Persistence;

/// <summary>Modèle EF et migrations de Directory, sans base : isolation par établissement, position géographique et données initiales.</summary>
public sealed class ModelAndMigrationTests
{
    private static DirectoryDbContext NewContext(Guid? establishmentId = null)
    {
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x", npgsql => npgsql.UseNetTopologySuite())
            .Options;
        var accessor = new Mock<IEstablishmentContext>();
        accessor.SetupGet(c => c.EstablishmentId).Returns(establishmentId);
        return new DirectoryDbContext(options, accessor.Object);
    }

    private static IEnumerable<string> RlsStatements() =>
        new InitialCreate().UpOperations.OfType<SqlOperation>().Select(op => op.Sql);

    [Fact]
    public void Given_Model_When_CheckingScopedEntities_Then_EveryEstablishmentScopedEntityHasAGlobalFilter()
    {
        using var context = NewContext();

        var scoped = context.Model.GetEntityTypes().Where(type => typeof(IEstablishmentScoped).IsAssignableFrom(type.ClrType)).ToList();

        scoped.Select(type => type.ClrType.Name).ShouldBe(["EstablishmentDocument", "EstablishmentPractitioner", "EstablishmentSettings", "Site"], ignoreOrder: true);
        scoped.ShouldAllBe(type => type.GetDeclaredQueryFilters().Count > 0);
    }

    [Fact]
    public void Given_Model_When_CheckingTheEstablishmentRoot_Then_ItIsFilteredOnItsOwnId()
    {
        using var context = NewContext();

        context.Model.FindEntityType(typeof(Establishment))!.GetDeclaredQueryFilters().ShouldNotBeEmpty();
    }

    [Fact]
    public void Given_Model_When_CheckingTransverseTables_Then_TheyHaveNoFilter()
    {
        using var context = NewContext();

        context.Model.FindEntityType(typeof(ReferentialEntry))!.GetDeclaredQueryFilters().ShouldBeEmpty();
        context.Model.FindEntityType(typeof(ProfessionalState))!.GetDeclaredQueryFilters().ShouldBeEmpty();
    }

    [Fact]
    public void Given_Model_When_CheckingSites_Then_LocationIsAGistIndexedGeographyPoint()
    {
        using var context = NewContext();

        var site = context.Model.FindEntityType(typeof(Site))!;
        var location = site.FindProperty("Location")!;

        location.GetColumnType().ShouldBe("geography(Point,4326)");
        site.GetIndexes().ShouldContain(index => index.Properties.Any(p => p.Name == "Location") && index.GetMethod() == "gist");
    }

    [Fact]
    public void Given_ContextSwitchedAfterConstruction_When_ReadingTheFilterSource_Then_TheLiveValueIsUsed()
    {
        var accessor = new Mock<IEstablishmentContext>();
        var options = new DbContextOptionsBuilder<DirectoryDbContext>().UseNpgsql("Host=localhost;Database=x;Username=x;Password=x", n => n.UseNetTopologySuite()).Options;
        using var context = new DirectoryDbContext(options, accessor.Object);
        var id = Guid.NewGuid();

        context.CurrentEstablishmentId.ShouldBeNull();
        accessor.SetupGet(c => c.EstablishmentId).Returns(id);

        context.CurrentEstablishmentId.ShouldBe(id);
    }

    [Theory]
    [InlineData("Establishments", "Id")]
    [InlineData("Sites", "EstablishmentId")]
    [InlineData("EstablishmentSettings", "EstablishmentId")]
    [InlineData("EstablishmentDocuments", "EstablishmentId")]
    [InlineData("EstablishmentPractitioners", "EstablishmentId")]
    public void Given_Migration_When_ReadingTheRlsStatements_Then_EachMultiEstablishmentTableHasForcedRlsAndAPolicy(string table, string column)
    {
        var sql = string.Join("\n", RlsStatements());

        sql.ShouldContain($"ALTER TABLE \"{table}\" ENABLE ROW LEVEL SECURITY");
        sql.ShouldContain($"ALTER TABLE \"{table}\" FORCE ROW LEVEL SECURITY");
        sql.ShouldContain($"CREATE POLICY establishment_isolation ON \"{table}\"");
        sql.ShouldContain($"\"{column}\" = NULLIF(current_setting('app.establishment_id', true), '')::uuid");
    }

    [Fact]
    public void Given_Migration_When_ReadingTheRlsStatements_Then_TransverseTablesAreNotProtected()
    {
        var sql = string.Join("\n", RlsStatements());

        sql.ShouldNotContain("ON \"ReferentialEntries\"");
        sql.ShouldNotContain("ON \"ProfessionalStates\"");
    }

    [Fact]
    public void Given_Migration_When_ReadingTheSystemRoleSql_Then_ItIsLimitedToTwoViewsAndColumnGrants()
    {
        var sql = string.Join("\n", RlsStatements());

        sql.ShouldContain("CREATE VIEW pending_establishment_verifications WITH (security_invoker = true)");
        sql.ShouldContain("CREATE VIEW practitioner_establishments WITH (security_invoker = true)");
        sql.ShouldContain("IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_directory_system')");
        sql.ShouldNotContain("BYPASSRLS");
        sql.ShouldNotContain("GRANT ALL");
        sql.ShouldNotContain("\"Phone\"");
        sql.ShouldNotContain("\"LegalId\"");
    }

    [Fact]
    public void Given_SystemContext_When_ReadingItsModel_Then_ItMapsExactlyTheThreeViewsWithIdentifiersAndLabelsOnly()
    {
        var options = new DbContextOptionsBuilder<DirectorySystemDbContext>().UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x").Options;
        using var context = new DirectorySystemDbContext(options);

        var views = context.Model.GetEntityTypes().Select(type => type.GetViewName()).Order(StringComparer.Ordinal).ToList();
        var tables = context.Model.GetEntityTypes().Select(type => type.GetTableName()).Where(name => name is not null).ToList();

        views.ShouldBe(["admin_establishment_search", "pending_establishment_verifications", "practitioner_establishments"]);
        tables.ShouldBeEmpty();
        context.Model.GetEntityTypes().SelectMany(type => type.GetProperties()).Select(property => property.GetColumnName())
            .Order(StringComparer.Ordinal).ShouldBe(["DocumentIds", "EstablishmentId", "EstablishmentId", "EstablishmentId", "Kind", "Name", "Name", "ProfessionalId", "Status", "SubmittedAt"]);
    }

    // RCT-12-20 (extension de D3) : la troisième vue vit dans sa propre migration ; mêmes garde-fous que les deux premières (security_invoker, SELECT seulement,
    // aucune colonne de contact ni d'adresse, aucun BYPASSRLS).
    [Fact]
    public void Given_SearchViewMigration_When_ReadingItsSql_Then_ItExposesOnlyIdentifierNameKindStatusAndGrantsSelectOnly()
    {
        var sql = string.Join("\n", new AddAdminEstablishmentSearchView().UpOperations.OfType<SqlOperation>().Select(op => op.Sql));

        sql.ShouldContain("CREATE VIEW admin_establishment_search WITH (security_invoker = true)");
        sql.ShouldContain("WHERE e.\"DeletedAt\" IS NULL");
        sql.ShouldContain("IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_directory_system')");
        sql.ShouldContain("GRANT SELECT ON admin_establishment_search TO healthy_directory_system");
        sql.ShouldContain("GRANT SELECT (\"Kind\", \"DeletedAt\") ON \"Establishments\" TO healthy_directory_system");
        sql.ShouldContain("CREATE POLICY system_read_search ON \"Establishments\" FOR SELECT TO healthy_directory_system");
        sql.ShouldNotContain("BYPASSRLS");
        sql.ShouldNotContain("GRANT ALL");
        foreach (var forbidden in new[] { "\"Phone\"", "\"LegalId\"", "\"Address\"", "\"Latitude\"", "\"RejectionReason\"" })
            sql.ShouldNotContain(forbidden);
        sql.Split('\n').Where(line => line.Contains("GRANT", StringComparison.Ordinal)).ShouldAllBe(line => line.TrimStart().StartsWith("GRANT SELECT", StringComparison.Ordinal));
    }

    [Fact]
    public void Given_Migration_When_ReadingTheSystemRoleGrants_Then_OnlySelectOnTheTwoViewsAndColumns()
    {
        var grants = RlsStatements().SelectMany(sql => sql.Split('\n')).Where(line => line.Contains("healthy_directory_system", StringComparison.Ordinal) && line.Contains("GRANT", StringComparison.Ordinal)).ToList();

        grants.ShouldNotBeEmpty();
        grants.ShouldAllBe(line => line.TrimStart().StartsWith("GRANT SELECT", StringComparison.Ordinal));
        grants.ShouldContain(line => line.Contains("pending_establishment_verifications, practitioner_establishments", StringComparison.Ordinal));
    }

    [Fact]
    public void Given_SeedResource_When_Read_Then_ItHolds13Communes10Professions22Specialties()
    {
        var seed = ReadSeed();

        seed.Count(e => e.Kind == "communes").ShouldBe(13);
        seed.Count(e => e.Kind == "professions").ShouldBe(10);
        seed.Count(e => e.Kind == "specialties").ShouldBe(22);
        seed.Select(e => (e.Kind, e.Code)).Distinct().Count().ShouldBe(seed.Count);
    }

    [Theory]
    [InlineData("medecin", true)]
    [InlineData("chirurgien-dentiste", true)]
    [InlineData("pharmacien", true)]
    [InlineData("sage-femme", true)]
    [InlineData("infirmier", false)]
    [InlineData("kinesitherapeute", false)]
    [InlineData("psychologue", false)]
    [InlineData("orthophoniste", false)]
    [InlineData("dieteticien", false)]
    [InlineData("technicien-laboratoire", false)]
    public void Given_SeedProfessions_When_Read_Then_OrderRegistrationMatchesTheValidatedDecision(string code, bool requiresOrder)
    {
        ReadSeed().Single(e => e.Kind == "professions" && e.Code == code).RequiresOrderRegistration.ShouldBe(requiresOrder);
    }

    [Fact]
    public void Given_SeedEntries_When_ValidatedByTheDomain_Then_EveryEntryIsValid()
    {
        foreach (var entry in ReadSeed())
        {
            ReferentialEntry.Create(entry.Kind, entry.Code, entry.Label, entry.ParentCode, true, entry.RequiresOrderRegistration).IsSuccess.ShouldBeTrue(entry.Code);
        }
    }

    private static List<SeedEntry> ReadSeed()
    {
        using var stream = typeof(DirectoryDbContext).Assembly.GetManifestResourceStream("Healthy.Directory.Seed.referentials.json")!;
        return JsonSerializer.Deserialize<List<SeedEntry>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private sealed record SeedEntry(string Kind, string Code, string Label, string? ParentCode, bool? RequiresOrderRegistration);
}
