using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Directory.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Shouldly;

namespace Healthy.Directory.Infrastructure.Tests.Persistence;

/// <summary>Projection de recherche et quartiers, sans base (itération 14, D3, D7) : migrations, colonnes générées, index, absence de RLS, données de quartiers.</summary>
public sealed class SearchProjectionModelTests
{
    private static IEnumerable<object?[]> Rows(IEnumerable<InsertDataOperation> operations) =>
        operations.SelectMany(op => Enumerable.Range(0, op.Values.GetLength(0)).Select(i => Enumerable.Range(0, op.Values.GetLength(1)).Select(j => op.Values[i, j]).ToArray()));

    [Fact]
    public void Given_NeighbourhoodSeed_When_Reading_Then_ThereAreSeventyNineUniqueCodesEachUnderAnAbidjanCommune()
    {
        var communes = Rows(new SeedReferentials().UpOperations.OfType<InsertDataOperation>())
            .Where(r => (string?)r[0] == "communes").Select(r => (string)r[1]!).ToHashSet();
        var neighbourhoods = Rows(new SeedNeighbourhoods().UpOperations.OfType<InsertDataOperation>()).ToList();

        neighbourhoods.Count.ShouldBe(79);
        neighbourhoods.Select(r => (string)r[1]!).Distinct().Count().ShouldBe(79);
        neighbourhoods.ShouldAllBe(r => (string?)r[0] == "neighbourhoods" && (bool)r[4]!);
        communes.Count.ShouldBe(13);
        foreach (var row in neighbourhoods)
        {
            var code = (string)row[1]!;
            var parent = (string)row[3]!;
            communes.ShouldContain(parent);
            code.ShouldStartWith(parent + "-");
            ((string)row[2]!).ShouldNotBeNullOrWhiteSpace();
        }

        neighbourhoods.Select(r => (string)r[1]!).ShouldContain("yopougon-niangon");
        neighbourhoods.Select(r => (string)r[1]!).ShouldContain("cocody-riviera-2");
    }

    [Fact]
    public void Given_NeighbourhoodSeedDown_When_Reading_Then_ItDeletesExactlyTheSeededEntries()
    {
        var deleted = new SeedNeighbourhoods().DownOperations.OfType<DeleteDataOperation>().ToList();

        deleted.Sum(op => op.KeyValues.GetLength(0)).ShouldBe(79);
    }

    [Fact]
    public void Given_SearchProjectionMigration_When_Reading_Then_ItCreatesFiveTablesWithoutAnyRowLevelSecurity()
    {
        var migration = new AddSearchProjection();

        migration.UpOperations.OfType<CreateTableOperation>().Select(op => op.Name).ShouldBe(
            ["CoverageCatalogStates", "PractitionerAvailabilities", "PractitionerProfiles", "PublicActs", "SearchEntries"], ignoreOrder: true);
        migration.UpOperations.OfType<SqlOperation>().ShouldNotContain(op => op.Sql.Contains("ROW LEVEL SECURITY", StringComparison.OrdinalIgnoreCase) || op.Sql.Contains("POLICY", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Given_SearchEntriesTable_When_Reading_Then_LocationAndSearchVectorAreGeneratedAndIndexed()
    {
        var up = new AddSearchProjection().UpOperations;
        var table = up.OfType<CreateTableOperation>().Single(op => op.Name == "SearchEntries");

        table.Columns.Single(c => c.Name == "Location").ComputedColumnSql!.ShouldContain("ST_MakePoint");
        table.Columns.Single(c => c.Name == "SearchVector").ComputedColumnSql!.ShouldContain("to_tsvector('french'");
        table.PrimaryKey!.Columns.ShouldBe(["Kind", "TargetId", "SiteId"]);

        var indexes = up.OfType<CreateIndexOperation>().Where(i => i.Table == "SearchEntries").ToList();
        indexes.ShouldContain(i => i.Columns.SequenceEqual(new[] { "SearchVector" }) && (string?)i["Npgsql:IndexMethod"] == "gin");
        indexes.ShouldContain(i => i.Columns.SequenceEqual(new[] { "Location" }) && (string?)i["Npgsql:IndexMethod"] == "gist");
        indexes.ShouldContain(i => i.Columns.SequenceEqual(new[] { "NameNormalized" }) && (string?)i["Npgsql:IndexMethod"] == "gin" && ((string[]?)i["Npgsql:IndexOperators"])!.Contains("gin_trgm_ops"));
        indexes.ShouldContain(i => i.Columns.SequenceEqual(new[] { "NextAvailableAt" }));
    }

    [Fact]
    public void Given_Model_When_Reading_Then_TheSnapshotKnowsTheProjectionTables()
    {
        var options = new DbContextOptionsBuilder<DirectoryDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x", npgsql => npgsql.UseNetTopologySuite())
            .Options;
        using var context = new DirectoryDbContext(options);

        var tables = context.Model.GetEntityTypes().Select(type => type.GetTableName()).ToList();

        tables.ShouldContain("SearchEntries");
        tables.ShouldContain("PublicActs");
        tables.ShouldContain("PractitionerProfiles");
        tables.ShouldContain("PractitionerAvailabilities");
        tables.ShouldContain("CoverageCatalogStates");
    }
}
