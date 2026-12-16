using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Persistence;

/// <summary>
/// Test croisé entre deux patients pour chaque table à portée patient de l'itération 13 (<c>Coverages</c>, <c>DeletionRequests</c>, <c>Dependencies</c> ; CT-13-018, P4) :
/// sous <c>healthy_app</c>, le patient B ne lit, ne modifie, ne supprime ni n'insère aucune ligne du patient A ; sans contexte, aucune ligne n'est visible.
/// Les liens (<c>Dependencies</c>) sont en plus visibles du co-responsable par la fonction <c>patient_is_guardian_of</c> (SECURITY DEFINER), sans récursion de la politique.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PatientRlsIsolationTests(PostgreSqlFixture postgres)
{
    private sealed record World(PatientDatabase Db, Guid A, Guid B, Guid ChildOfA, Guid ChildOfB, Guid CoGuardianOfA, Guid LinkA, Guid LinkB, Guid LinkCo);

    private async Task<World> SeedAsync()
    {
        var db = await PatientDatabase.CreateAsync(postgres);
        var a = await db.SeedPatientAsync("+2250700000001");
        var b = await db.SeedPatientAsync("+2250700000002");
        var co = await db.SeedPatientAsync("+2250700000003");
        var childA = await db.SeedPatientAsync();
        var childB = await db.SeedPatientAsync();
        await db.SeedCoverageAsync(a);
        await db.SeedCoverageAsync(b);
        await db.SeedDeletionRequestAsync(a);
        await db.SeedDeletionRequestAsync(b);
        var linkA = await db.SeedDependencyAsync(a, childA);
        var linkB = await db.SeedDependencyAsync(b, childB);
        var linkCo = await db.SeedDependencyAsync(co, childA);
        return new World(db, a, b, childA, childB, co, linkA, linkB, linkCo);
    }

    [Theory]
    [InlineData("Coverages")]
    [InlineData("DeletionRequests")]
    public async Task Given_TwoPatients_When_ReadingUnderEachContext_Then_EachSeesOnlyItsRows(string table)
    {
        var w = await SeedAsync();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        var sql = $"SELECT count(*) FROM \"{table}\" WHERE \"PatientId\" = @id";
        (await PatientDatabase.ScalarAsync(asA, sql, ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asB, sql, ("id", w.A))).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(asB, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(anonymous, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(0);
    }

    [Theory]
    [InlineData("Coverages", "Number")]
    [InlineData("DeletionRequests", "KeycloakUserId")]
    public async Task Given_TwoPatients_When_BWritesOnAsRows_Then_NothingIsUpdatedOrDeleted(string table, string setColumn)
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ExecuteAsync(asB, $"UPDATE \"{table}\" SET \"{setColumn}\" = 'x' WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asB, $"DELETE FROM \"{table}\" WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(0);

        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        (await PatientDatabase.ScalarAsync(asA, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ContextOfB_When_InsertingRowsOfA_Then_TheDatabaseRefusesEachTable()
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        var coverage = await Should.ThrowAsync<PostgresException>(() => PatientDatabase.ExecuteAsync(
            asB, "INSERT INTO \"Coverages\" (\"Id\", \"PatientId\", \"Kind\", \"Number\") VALUES (@id, @p, 'cmu', 'X')", ("id", Guid.NewGuid()), ("p", w.A)));
        coverage.SqlState.ShouldBe("42501");

        var request = await Should.ThrowAsync<PostgresException>(() => PatientDatabase.ExecuteAsync(
            asB, "INSERT INTO \"DeletionRequests\" (\"Id\", \"PatientId\", \"RequestedAt\", \"EffectiveAt\") VALUES (@id, @p, now(), now())", ("id", Guid.NewGuid()), ("p", w.A)));
        request.SqlState.ShouldBe("42501");

        // B ne peut pas se faire passer pour responsable de l'enfant de A.
        var link = await Should.ThrowAsync<PostgresException>(() => PatientDatabase.ExecuteAsync(
            asB,
            "INSERT INTO \"Dependencies\" (\"Id\", \"GuardianPatientId\", \"DependentPatientId\", \"Relationship\", \"LegalRepresentative\", \"CreatedAt\") VALUES (@id, @g, @d, 'parent', true, now())",
            ("id", Guid.NewGuid()), ("g", w.A), ("d", w.ChildOfA)));
        link.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_LinksOfA_When_BReadsThem_Then_BSeesOnlyItsOwnLinks()
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM \"Dependencies\"")).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM \"Dependencies\" WHERE \"Id\" = @id", ("id", w.LinkA))).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM \"Dependencies\" WHERE \"Id\" = @id", ("id", w.LinkCo))).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM \"Dependencies\" WHERE \"Id\" = @id", ("id", w.LinkB))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_LinksOfA_When_BUpdatesOrDeletesThem_Then_NothingChanges()
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        foreach (var link in new[] { w.LinkA, w.LinkCo })
        {
            (await PatientDatabase.ExecuteAsync(asB, "UPDATE \"Dependencies\" SET \"Relationship\" = 'x' WHERE \"Id\" = @id", ("id", link))).ShouldBe(0);
            (await PatientDatabase.ExecuteAsync(asB, "DELETE FROM \"Dependencies\" WHERE \"Id\" = @id", ("id", link))).ShouldBe(0);
        }

        await using var admin = await PatientDatabase.OpenAsync(w.Db.AdminConnectionString);
        (await PatientDatabase.ScalarAsync(admin, "SELECT count(*) FROM \"Dependencies\"")).ShouldBe(3);
    }

    [Fact]
    public async Task Given_NoPatientContext_When_ReadingOrWritingLinks_Then_NoRowIsVisibleNorWritable()
    {
        var w = await SeedAsync();
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"Dependencies\"")).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(anonymous, "DELETE FROM \"Dependencies\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TwoGuardiansOfTheSameChild_When_EachReads_Then_BothSeeTheLinksOfThatChildButNotOthers()
    {
        var w = await SeedAsync();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asCo = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.CoGuardianOfA);
        await using var asChild = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.ChildOfA);

        // A voit son lien et celui du co-responsable (fonction SECURITY DEFINER), jamais ceux de B.
        (await PatientDatabase.ScalarAsync(asA, "SELECT count(*) FROM \"Dependencies\"")).ShouldBe(2);
        (await PatientDatabase.ScalarAsync(asCo, "SELECT count(*) FROM \"Dependencies\"")).ShouldBe(2);
        // La personne à charge voit les liens qui la concernent.
        (await PatientDatabase.ScalarAsync(asChild, "SELECT count(*) FROM \"Dependencies\"")).ShouldBe(2);
        (await PatientDatabase.ScalarAsync(asA, "SELECT count(*) FROM \"Dependencies\" WHERE \"Id\" = @id", ("id", w.LinkB))).ShouldBe(0);
    }

    [Fact]
    public async Task Given_HealthyApp_When_CallingTheGuardianFunction_Then_ItAnswersForTheActivePatientOnly()
    {
        var w = await SeedAsync();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ScalarAsync(asA, "SELECT count(*) FROM (SELECT 1 WHERE patient_is_guardian_of(@c)) t", ("c", w.ChildOfA))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM (SELECT 1 WHERE patient_is_guardian_of(@c)) t", ("c", w.ChildOfA))).ShouldBe(0);
    }

    [Fact]
    public async Task Given_SupportView_When_ReadUnderHealthyApp_Then_ItIsReadableWithoutContext()
    {
        var w = await SeedAsync();
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM support_patient_accounts WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(anonymous, "SELECT \"DependentsCount\" FROM support_patient_accounts WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(1);
    }
}
