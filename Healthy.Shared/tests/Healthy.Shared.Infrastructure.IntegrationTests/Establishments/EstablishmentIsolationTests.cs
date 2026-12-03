using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Establishments;

/// <summary>
/// Preuve d'isolation (itération 09, Task 6) : le schéma est créé sous <c>healthy_migrator</c>, les tests s'exécutent sous <c>healthy_app</c>
/// (soumis à la RLS). Couvre CT-09-003, CT-09-004, CT-09-005, CT-09-011 et le refus d'écriture hors établissement.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class EstablishmentIsolationTests(PostgreSqlFixture postgres)
{
    private static readonly Guid EstablishmentA = Guid.NewGuid();
    private static readonly Guid EstablishmentB = Guid.NewGuid();
    private static readonly Guid PatientOne = Guid.NewGuid();
    private static readonly Guid PatientTwo = Guid.NewGuid();

    private async Task<IsolationHarness> SeededAsync(string name, string? appConnectionOverrides = null)
    {
        var harness = await IsolationHarness.CreateAsync(postgres, name, appConnectionOverrides);
        await harness.SeedAsync(
            IsolationHarness.Item(EstablishmentA, PatientOne, "a-p1"),
            IsolationHarness.Item(EstablishmentA, PatientTwo, "a-p2"),
            IsolationHarness.Item(EstablishmentB, PatientOne, "b-p1"),
            IsolationHarness.Item(EstablishmentB, PatientTwo, "b-p2"));
        return harness;
    }

    private static Task<List<string>> LabelsAsync(IsolationTestDbContext db) =>
        db.Items.Select(i => i.Label).OrderBy(l => l).ToListAsync();

    // CT-09-003

    [Fact]
    public async Task Given_RowsOfTwoEstablishments_When_ReadingUnderA_Then_NoRowOfBWithLinq()
    {
        var harness = await SeededAsync("iso_linq");

        var labels = await harness.AsAppAsync(EstablishmentA, null, LabelsAsync);

        labels.ShouldBe(["a-p1", "a-p2"]);
    }

    [Fact]
    public async Task Given_RowsOfTwoEstablishments_When_ReadingUnderAWithRawSqlAndNoEfFilter_Then_RlsStillReturnsNoRowOfB()
    {
        var harness = await SeededAsync("iso_raw");

        var (viaEntities, viaScalar) = await harness.AsAppAsync(EstablishmentA, null, async db =>
        {
            var entities = await db.Items.FromSqlRaw("SELECT * FROM isolation_items").IgnoreQueryFilters().Select(i => i.Label).OrderBy(l => l).ToListAsync();
            var count = await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM isolation_items").SingleAsync();
            return (entities, count);
        });

        viaEntities.ShouldBe(["a-p1", "a-p2"]);
        viaScalar.ShouldBe(2);
    }

    [Fact]
    public async Task Given_RowsOfTwoEstablishments_When_ReadingUnderASynchronously_Then_OnlyARows()
    {
        var harness = await SeededAsync("iso_sync");

        var labels = await harness.AsAppAsync(EstablishmentA, null, db => Task.FromResult(db.Items.Select(i => i.Label).OrderBy(l => l).ToList()));

        labels.ShouldBe(["a-p1", "a-p2"]);
    }

    // CT-09-004

    [Fact]
    public async Task Given_PatientScope_When_Reading_Then_OnlyRowsOfThePatientInEveryEstablishment()
    {
        var harness = await SeededAsync("iso_patient");

        var labels = await harness.AsAppAsync(null, PatientOne, LabelsAsync);

        labels.ShouldBe(["a-p1", "b-p1"]);
    }

    [Fact]
    public async Task Given_EstablishmentAndPatientScopes_When_Reading_Then_RowsOfTheEstablishmentOrOfThePatient()
    {
        var harness = await SeededAsync("iso_both");

        var labels = await harness.AsAppAsync(EstablishmentA, PatientOne, LabelsAsync);

        labels.ShouldBe(["a-p1", "a-p2", "b-p1"]);
    }

    // CT-09-005

    [Fact]
    public async Task Given_NoContext_When_Reading_Then_ZeroRowsAndNoException()
    {
        var harness = await SeededAsync("iso_nocontext");

        var labels = await harness.AsAppAsync(null, null, LabelsAsync);

        labels.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PooledConnectionWithoutResetOnClose_When_SecondRequestHasNoContext_Then_NoLeakAndSameBackend()
    {
        // Une seule connexion physique, sans réinitialisation par le pilote : seul l'intercepteur peut empêcher la fuite du contexte précédent.
        var harness = await SeededAsync("iso_pool", "Maximum Pool Size=1;No Reset On Close=true");

        var (firstPid, firstLabels) = await harness.AsAppAsync(EstablishmentA, null, async db => (await BackendPidAsync(db), await LabelsAsync(db)));
        var (secondPid, secondLabels) = await harness.AsAppAsync(null, null, async db => (await BackendPidAsync(db), await LabelsAsync(db)));

        secondPid.ShouldBe(firstPid, "the test must reuse the same physical connection to prove the point");
        firstLabels.ShouldBe(["a-p1", "a-p2"]);
        secondLabels.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PooledConnection_When_SuccessiveRequestsUseOtherEstablishments_Then_EachSeesItsOwnRows()
    {
        var harness = await SeededAsync("iso_pool_switch", "Maximum Pool Size=1;No Reset On Close=true");

        var forA = await harness.AsAppAsync(EstablishmentA, null, LabelsAsync);
        var forB = await harness.AsAppAsync(EstablishmentB, null, LabelsAsync);
        var forNone = await harness.AsAppAsync(null, null, LabelsAsync);

        forA.ShouldBe(["a-p1", "a-p2"]);
        forB.ShouldBe(["b-p1", "b-p2"]);
        forNone.ShouldBeEmpty();
    }

    // CT-09-011

    [Fact]
    public async Task Given_TwoSuccessiveDbContexts_When_UnderAThenB_Then_EfFilterAloneIsolatesEachOfThem()
    {
        var harness = await SeededAsync("iso_filter_only");

        // Superutilisateur : la RLS est contournée, seul le filtre EF limite les lignes.
        var forA = await harness.AsSuperuserAsync(EstablishmentA, null, LabelsAsync);
        var forB = await harness.AsSuperuserAsync(EstablishmentB, null, LabelsAsync);
        var unfiltered = await harness.AsSuperuserAsync(EstablishmentA, null, db => db.Items.IgnoreQueryFilters().CountAsync());

        forA.ShouldBe(["a-p1", "a-p2"]);
        forB.ShouldBe(["b-p1", "b-p2"]);
        unfiltered.ShouldBe(4, "the superuser sees every row: only the EF filter isolated the two reads above");
    }

    [Fact]
    public async Task Given_TwoSuccessiveDbContexts_When_UnderAThenB_Then_RlsAloneIsolatesEachOfThem()
    {
        var harness = await SeededAsync("iso_rls_only");

        // Rôle applicatif sans filtre EF : seule la RLS limite les lignes.
        var forA = await harness.AsAppAsync(EstablishmentA, null, db => db.Items.IgnoreQueryFilters().Select(i => i.Label).OrderBy(l => l).ToListAsync());
        var forB = await harness.AsAppAsync(EstablishmentB, null, db => db.Items.IgnoreQueryFilters().Select(i => i.Label).OrderBy(l => l).ToListAsync());

        forA.ShouldBe(["a-p1", "a-p2"]);
        forB.ShouldBe(["b-p1", "b-p2"]);
    }

    [Fact]
    public async Task Given_ConcurrentRequests_When_EachUnderItsOwnEstablishment_Then_NoCrossContamination()
    {
        var harness = await SeededAsync("iso_concurrent");

        var tasks = Enumerable.Range(0, 20)
            .Select(i => i % 2 == 0
                ? harness.AsAppAsync(EstablishmentA, null, LabelsAsync)
                : harness.AsAppAsync(EstablishmentB, null, LabelsAsync))
            .ToList();
        var results = await Task.WhenAll(tasks);

        for (var i = 0; i < results.Length; i++)
            results[i].ShouldBe(i % 2 == 0 ? ["a-p1", "a-p2"] : ["b-p1", "b-p2"]);
    }

    // Écritures

    [Fact]
    public async Task Given_ContextA_When_InsertingRowOfB_Then_RlsRejectsTheWrite()
    {
        var harness = await SeededAsync("iso_write_refused");

        var exception = await Should.ThrowAsync<DbUpdateException>(() => harness.AsAppAsync(EstablishmentA, null, async db =>
        {
            db.Items.Add(IsolationHarness.Item(EstablishmentB, Guid.NewGuid(), "intruder"));
            await db.SaveChangesAsync();
        }));

        var postgresException = exception.InnerException.ShouldBeOfType<PostgresException>();
        postgresException.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
        postgresException.MessageText.ShouldContain("row-level security");

        var labels = await harness.AsAppAsync(EstablishmentB, null, LabelsAsync);
        labels.ShouldNotContain("intruder");
    }

    [Fact]
    public async Task Given_ContextA_When_InsertingRowOfA_Then_WriteIsAccepted()
    {
        var harness = await SeededAsync("iso_write_ok");

        await harness.AsAppAsync(EstablishmentA, null, async db =>
        {
            db.Items.Add(IsolationHarness.Item(EstablishmentA, Guid.NewGuid(), "new-a"));
            await db.SaveChangesAsync();
        });

        (await harness.AsAppAsync(EstablishmentA, null, LabelsAsync)).ShouldContain("new-a");
    }

    [Fact]
    public async Task Given_NoContext_When_InsertingARow_Then_RlsRejectsTheWrite()
    {
        var harness = await SeededAsync("iso_write_nocontext");

        var exception = await Should.ThrowAsync<DbUpdateException>(() => harness.AsAppAsync(null, null, async db =>
        {
            db.Items.Add(IsolationHarness.Item(EstablishmentA, Guid.NewGuid(), "no-context"));
            await db.SaveChangesAsync();
        }));

        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task Given_ContextA_When_MovingARowToB_Then_WithCheckRejectsTheUpdate()
    {
        var harness = await SeededAsync("iso_write_move");

        var exception = await Should.ThrowAsync<DbUpdateException>(() => harness.AsAppAsync(EstablishmentA, null, async db =>
        {
            var row = await db.Items.FirstAsync(i => i.Label == "a-p1");
            row.EstablishmentId = EstablishmentB;
            await db.SaveChangesAsync();
        }));

        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task Given_ContextA_When_UpdatingOrDeletingRowsOfB_Then_NoRowIsAffected()
    {
        var harness = await SeededAsync("iso_write_hidden");

        var (updated, deleted) = await harness.AsAppAsync(EstablishmentA, null, async db =>
        {
            var u = await db.Items.IgnoreQueryFilters().Where(i => i.Label == "b-p1").ExecuteUpdateAsync(s => s.SetProperty(i => i.Label, "hacked"));
            var d = await db.Items.IgnoreQueryFilters().Where(i => i.EstablishmentId == EstablishmentB).ExecuteDeleteAsync();
            return (u, d);
        });

        updated.ShouldBe(0);
        deleted.ShouldBe(0);
        (await harness.AsAppAsync(EstablishmentB, null, LabelsAsync)).ShouldBe(["b-p1", "b-p2"]);
    }

    [Fact]
    public async Task Given_PatientContext_When_InsertingRowOfAnotherEstablishmentForThatPatient_Then_AcceptedAtDatabaseLevel_D13()
    {
        // Limite assumée (D13) : la politique est identique en USING et WITH CHECK ; une écriture au titre d'un patient est acceptée dans tout
        // établissement au niveau base. Son contrôle relève de IAccessGuard (itération 11). Ce test fige le comportement pour le rendre visible.
        var harness = await SeededAsync("iso_d13");

        await harness.AsAppAsync(null, PatientOne, async db =>
        {
            db.Items.Add(IsolationHarness.Item(EstablishmentB, PatientOne, "patient-writes-in-b"));
            await db.SaveChangesAsync();
        });

        (await harness.AsAppAsync(EstablishmentB, null, LabelsAsync)).ShouldContain("patient-writes-in-b");
    }

    private static async Task<int> BackendPidAsync(IsolationTestDbContext db) =>
        await db.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
}
