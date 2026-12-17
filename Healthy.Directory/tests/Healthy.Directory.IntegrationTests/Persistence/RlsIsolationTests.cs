using Healthy.Directory.Domain;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Persistence;

/// <summary>
/// Test croisé entre deux établissements pour chaque table multi-établissements (convention 9.E, DAT § 3) : sous <c>healthy_app</c>, l'établissement B ne lit,
/// ne modifie, ne supprime ni n'insère aucune ligne de l'établissement A ; sans contexte, aucune ligne n'est visible. Les contrôles bruts passent par SQL, donc
/// par la seule RLS (le filtre global EF est vérifié à part).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class RlsIsolationTests(PostGisFixture postgis)
{
    public static TheoryData<string, string> Tables => new()
    {
        { "Establishments", "Id" },
        { "Sites", "EstablishmentId" },
        { "EstablishmentSettings", "EstablishmentId" },
        { "EstablishmentDocuments", "EstablishmentId" },
        { "EstablishmentPractitioners", "EstablishmentId" }
    };

    [Theory]
    [MemberData(nameof(Tables))]
    public async Task Given_TwoEstablishments_When_ReadingUnderEachContext_Then_EachSeesOnlyItsRows(string table, string column)
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var a = await database.SeedEstablishmentAsync("Clinique A");
        var b = await database.SeedEstablishmentAsync("Clinique B");

        await using var asA = await DirectoryDatabase.OpenAsync(database.AppConnectionString, a.EstablishmentId);
        await using var asB = await DirectoryDatabase.OpenAsync(database.AppConnectionString, b.EstablishmentId);
        await using var anonymous = await DirectoryDatabase.OpenAsync(database.AppConnectionString);

        var sql = $"SELECT count(*) FROM \"{table}\" WHERE \"{column}\" = @id";
        (await DirectoryDatabase.ScalarAsync(asA, sql, ("id", a.EstablishmentId))).ShouldBe(1);
        (await DirectoryDatabase.ScalarAsync(asB, sql, ("id", a.EstablishmentId))).ShouldBe(0);
        (await DirectoryDatabase.ScalarAsync(asB, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
        (await DirectoryDatabase.ScalarAsync(anonymous, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(Tables))]
    public async Task Given_TwoEstablishments_When_BWritesOnAsRows_Then_NothingIsUpdatedOrDeleted(string table, string column)
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var a = await database.SeedEstablishmentAsync("Clinique A");
        var b = await database.SeedEstablishmentAsync("Clinique B");

        await using var asB = await DirectoryDatabase.OpenAsync(database.AppConnectionString, b.EstablishmentId);

        (await DirectoryDatabase.ExecuteAsync(asB, $"UPDATE \"{table}\" SET \"UpdatedAt\" = now() WHERE \"{column}\" = @id", ("id", a.EstablishmentId))).ShouldBe(0);
        (await DirectoryDatabase.ExecuteAsync(asB, $"DELETE FROM \"{table}\" WHERE \"{column}\" = @id", ("id", a.EstablishmentId))).ShouldBe(0);

        await using var asA = await DirectoryDatabase.OpenAsync(database.AppConnectionString, a.EstablishmentId);
        (await DirectoryDatabase.ScalarAsync(asA, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ContextOfB_When_InsertingRowsOfA_Then_TheDatabaseRefusesEachTable()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var a = await database.SeedEstablishmentAsync("Clinique A");
        var b = await database.SeedEstablishmentAsync("Clinique B");
        var accessor = new EstablishmentContext();

        async Task AssertRefusedAsync(Action<Healthy.Directory.Infrastructure.Persistence.DirectoryDbContext> add)
        {
            await using var context = database.NewAppContext(accessor);
            add(context);
            using (accessor.Use(b.EstablishmentId))
            {
                var failure = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
                failure.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe("42501");
            }
        }

        await AssertRefusedAsync(c => c.Sites.Add(Site.Create(a.EstablishmentId, "Intrus", "cocody", null, "Rue 1", null, null, null, null).Value));
        await AssertRefusedAsync(c => c.EstablishmentSettings.Add(EstablishmentSettings.CreateDefault(a.EstablishmentId, DateTime.UtcNow)));
        await AssertRefusedAsync(c => c.EstablishmentDocuments.Add(EstablishmentDocument.Create(Guid.NewGuid(), a.EstablishmentId, "x")));
        await AssertRefusedAsync(c => c.EstablishmentPractitioners.Add(EstablishmentPractitioner.Create(Guid.NewGuid(), a.EstablishmentId, Guid.NewGuid(), ["practitioner"], "active", DateTime.UtcNow)));
    }

    [Fact]
    public async Task Given_ContextOfB_When_InsertingAnEstablishmentWithAnotherId_Then_TheDatabaseRefuses()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var b = await database.SeedEstablishmentAsync("Clinique B");
        var accessor = new EstablishmentContext();
        await using var context = database.NewAppContext(accessor);
        context.Establishments.Add(Establishment.Create("Intrus", "clinic", null, null, "kc").Value);

        using (accessor.Use(b.EstablishmentId))
        {
            var failure = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
            failure.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe("42501");
        }
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_ReadingThroughEf_Then_TheGlobalFilterFollowsTheLiveContext()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var a = await database.SeedEstablishmentAsync("Clinique A");
        var b = await database.SeedEstablishmentAsync("Clinique B");
        var accessor = new EstablishmentContext();
        await using var context = database.NewAppContext(accessor);

        using (accessor.Use(a.EstablishmentId))
        {
            (await context.Sites.ToListAsync()).Select(s => s.EstablishmentId).ShouldBe([a.EstablishmentId]);
            (await context.Establishments.ToListAsync()).Select(e => e.Id).ShouldBe([a.EstablishmentId]);
        }

        // Même instance de contexte, autre établissement : un handler d'administration (Use(cible)) change de contexte après la construction.
        using (accessor.Use(b.EstablishmentId))
        {
            context.ChangeTracker.Clear();
            (await context.Sites.ToListAsync()).Select(s => s.EstablishmentId).ShouldBe([b.EstablishmentId]);
            (await context.Establishments.ToListAsync()).Select(e => e.Id).ShouldBe([b.EstablishmentId]);
        }

        (await context.Sites.ToListAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TransverseTables_When_ReadingWithoutContext_Then_TheyAreVisible()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var anonymous = await DirectoryDatabase.OpenAsync(database.AppConnectionString);

        (await DirectoryDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"ReferentialEntries\"")).ShouldBe(124); // 45 entrées de référentiel + 79 quartiers amorcés (itération 14, D7)
    }
}
