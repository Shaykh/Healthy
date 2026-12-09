using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Persistence;

/// <summary>Données initiales (D15), extensions PostGIS/unaccent/pg_trgm (D17) et position géographique des sites.</summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SeedAndGeographyTests(PostGisFixture postgis)
{
    [Fact]
    public async Task Given_MigratedDatabase_When_CountingTheSeed_Then_13Communes10Professions22SpecialtiesAndNoNeighbourhood()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var connection = await DirectoryDatabase.OpenAsync(database.AppConnectionString);

        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialEntries\" WHERE \"Kind\" = 'communes'")).ShouldBe(13);
        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialEntries\" WHERE \"Kind\" = 'professions'")).ShouldBe(10);
        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialEntries\" WHERE \"Kind\" = 'specialties'")).ShouldBe(22);
        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialEntries\" WHERE \"Active\" = false")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_ReadingProfessions_Then_OnlyMedecinDentistePharmacienAndSageFemmeRequireTheOrder()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var connection = await DirectoryDatabase.OpenAsync(database.AppConnectionString);

        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialEntries\" WHERE \"Kind\" = 'professions' AND \"RequiresOrderRegistration\" = true")).ShouldBe(4);
        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialEntries\" WHERE \"Code\" = 'infirmier' AND \"RequiresOrderRegistration\" = false")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_ListingExtensions_Then_PostgisUnaccentAndPgTrgmAreInstalled()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var connection = await DirectoryDatabase.OpenAsync(database.AdminConnectionString);

        (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM pg_extension WHERE extname IN ('postgis', 'unaccent', 'pg_trgm')")).ShouldBe(3);
    }

    [Fact]
    public async Task Given_SiteWithAPosition_When_Saved_Then_TheGeographyColumnHoldsThePointAndGistIndexesIt()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var seeded = await database.SeedEstablishmentAsync("Clinique");
        var accessor = new EstablishmentContext();
        await using var context = database.NewAppContext(accessor);
        var repository = new Healthy.Directory.IntegrationTests.Infrastructure.RepositoryFactory(context).Establishments();
        var site = Site.Create(seeded.EstablishmentId, "Annexe", "plateau", null, "Avenue 1", null, 5.32, -4.02, null).Value;

        using (accessor.Use(seeded.EstablishmentId))
        {
            await repository.AddSiteAsync(site, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var admin = await DirectoryDatabase.OpenAsync(database.AdminConnectionString);
        (await DirectoryDatabase.ScalarAsync(admin, "SELECT count(*) FROM \"Sites\" WHERE \"Id\" = @id AND ST_Y(\"Location\"::geometry) = 5.32 AND ST_X(\"Location\"::geometry) = -4.02", ("id", site.Id))).ShouldBe(1);
        (await DirectoryDatabase.ScalarAsync(admin, "SELECT count(*) FROM pg_indexes WHERE indexname = 'IX_Sites_Location' AND indexdef LIKE '%gist%'")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_SiteWithoutPosition_When_Saved_Then_TheGeographyColumnStaysNull()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var seeded = await database.SeedEstablishmentAsync("Clinique");
        var accessor = new EstablishmentContext();
        await using var context = database.NewAppContext(accessor);
        var site = Site.Create(seeded.EstablishmentId, "Sans position", "cocody", null, null, "Face a la pharmacie", null, null, null).Value;

        using (accessor.Use(seeded.EstablishmentId))
        {
            context.Sites.Add(site);
            await context.SaveChangesAsync();
        }

        await using var admin = await DirectoryDatabase.OpenAsync(database.AdminConnectionString);
        (await DirectoryDatabase.ScalarAsync(admin, "SELECT count(*) FROM \"Sites\" WHERE \"Id\" = @id AND \"Location\" IS NULL", ("id", site.Id))).ShouldBe(1);
    }
}
