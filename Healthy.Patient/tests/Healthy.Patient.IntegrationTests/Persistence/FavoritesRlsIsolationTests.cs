using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Persistence;

/// <summary>
/// Test croisé entre deux patients pour la table <c>favorites</c> (CT-14-013, P4) : sous <c>healthy_app</c>, le patient B ne lit, ne modifie, ne supprime ni n'insère aucun favori du patient A ;
/// sans contexte, aucune ligne n'est visible. La projection publique <c>directory_listings</c> est lisible sans contexte (aucune donnée de patient).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class FavoritesRlsIsolationTests(PostgreSqlFixture postgres)
{
    private sealed record World(PatientDatabase Db, Guid A, Guid B, Guid FavoriteA);

    private async Task<World> SeedAsync()
    {
        var db = await PatientDatabase.CreateAsync(postgres);
        var a = await db.SeedPatientAsync("+2250700000011");
        var b = await db.SeedPatientAsync("+2250700000012");
        var favoriteA = await db.SeedFavoriteAsync(a);
        await db.SeedFavoriteAsync(b);
        return new World(db, a, b, favoriteA);
    }

    [Fact]
    public async Task Given_TwoPatients_When_ReadingUnderEachContext_Then_EachSeesOnlyItsFavorites()
    {
        var w = await SeedAsync();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await PatientDatabase.ScalarAsync(asA, "SELECT count(*) FROM favorites WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM favorites WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM favorites")).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM favorites")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_FavoriteOfA_When_BUpdatesOrDeletesIt_Then_NothingChanges()
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ExecuteAsync(asB, "UPDATE favorites SET \"TargetKind\" = 'establishment' WHERE \"Id\" = @id", ("id", w.FavoriteA))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asB, "DELETE FROM favorites WHERE \"Id\" = @id", ("id", w.FavoriteA))).ShouldBe(0);

        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        (await PatientDatabase.ScalarAsync(asA, "SELECT count(*) FROM favorites")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ContextOfB_When_InsertingAFavoriteOfA_Then_TheDatabaseRefuses()
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        var refused = await Should.ThrowAsync<PostgresException>(() => PatientDatabase.ExecuteAsync(
            asB, "INSERT INTO favorites (\"Id\", \"PatientId\", \"TargetKind\", \"TargetId\", \"CreatedAt\") VALUES (@id, @p, 'professional', @t, now())",
            ("id", Guid.NewGuid()), ("p", w.A), ("t", Guid.NewGuid())));

        refused.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_NoPatientContext_When_WritingFavorites_Then_NothingIsWritable()
    {
        var w = await SeedAsync();
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await PatientDatabase.ExecuteAsync(anonymous, "DELETE FROM favorites")).ShouldBe(0);
        await Should.ThrowAsync<PostgresException>(() => PatientDatabase.ExecuteAsync(
            anonymous, "INSERT INTO favorites (\"Id\", \"PatientId\", \"TargetKind\", \"TargetId\", \"CreatedAt\") VALUES (@id, @p, 'professional', @t, now())",
            ("id", Guid.NewGuid()), ("p", w.A), ("t", Guid.NewGuid())));
    }

    [Fact]
    public async Task Given_PublicProjection_When_ReadingWithoutContext_Then_ItIsReadable()
    {
        var w = await SeedAsync();
        await w.Db.SeedListingAsync("professional", Guid.NewGuid(), "Dr Kouassi");
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM directory_listings")).ShouldBe(1);
    }
}
