using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Containers;

/// <summary>CT-12 (D17) : l'image de test est PostgreSQL 19 avec PostGIS, et les extensions de Directory s'installent dans une base créée par la fixture.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PostGisFixtureTests(PostGisFixture postgis)
{
    [Fact]
    public async Task Given_GeoDatabase_When_ReadingInstalledExtensions_Then_PostgisUnaccentAndTrigramArePresent()
    {
        var connectionString = await postgis.CreateGeoDatabaseAsync("geo_extensions");

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT extname FROM pg_extension", connection);
        var names = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                names.Add(reader.GetString(0));
        }

        names.ShouldContain("postgis");
        names.ShouldContain("unaccent");
        names.ShouldContain("pg_trgm");
    }

    [Fact]
    public async Task Given_GeoDatabase_When_ComputingADistanceBetweenTwoPoints_Then_TheGeographyTypeAnswers()
    {
        var connectionString = await postgis.CreateGeoDatabaseAsync("geo_distance");

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        // Plateau et Cocody (Abidjan) : quelques kilomètres.
        await using var command = new NpgsqlCommand(
            "SELECT ST_Distance(ST_SetSRID(ST_MakePoint(-4.0167, 5.3200), 4326)::geography, ST_SetSRID(ST_MakePoint(-3.9833, 5.3600), 4326)::geography)", connection);
        var meters = (double)(await command.ExecuteScalarAsync())!;

        meters.ShouldBeInRange(3_000d, 10_000d);
    }

    [Fact]
    public async Task Given_PostgreSqlVersion_When_ReadingIt_Then_ItIsMajorVersion19()
    {
        await using var connection = new NpgsqlConnection(postgis.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SHOW server_version_num", connection);
        var version = int.Parse((string)(await command.ExecuteScalarAsync())!);

        (version / 10_000).ShouldBe(19);
    }
}
