using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Healthy.Staff.Domain;
using Healthy.Staff.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Healthy.Staff.IntegrationTests.Persistence;

/// <summary>
/// Test croisé entre deux établissements pour chaque table multi-établissements de l'itération 12 (<c>Memberships</c>, <c>Acts</c> ; convention 9.E) : sous <c>healthy_app</c>,
/// l'établissement B ne lit, ne modifie, ne supprime ni n'insère aucune ligne de l'établissement A ; sans contexte, aucune ligne n'est visible. Les contrôles bruts passent
/// par SQL, donc par la seule RLS ; le filtre global EF est vérifié à part. Les tables transverses (professionnels, liens, référentiels) sont, elles, lisibles sans contexte.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class RlsIsolationTests(PostgreSqlFixture postgres)
{
    public static TheoryData<string> Tables => new() { "Memberships", "Acts" };

    [Theory]
    [MemberData(nameof(Tables))]
    public async Task Given_TwoEstablishments_When_ReadingUnderEachContext_Then_EachSeesOnlyItsRows(string table)
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var a = await database.SeedEstablishmentAsync();
        var b = await database.SeedEstablishmentAsync();

        await using var asA = await StaffDatabase.OpenAsync(database.AppConnectionString, a.EstablishmentId);
        await using var asB = await StaffDatabase.OpenAsync(database.AppConnectionString, b.EstablishmentId);
        await using var anonymous = await StaffDatabase.OpenAsync(database.AppConnectionString);

        var sql = $"SELECT count(*) FROM \"{table}\" WHERE \"EstablishmentId\" = @id";
        (await StaffDatabase.ScalarAsync(asA, sql, ("id", a.EstablishmentId))).ShouldBe(1);
        (await StaffDatabase.ScalarAsync(asB, sql, ("id", a.EstablishmentId))).ShouldBe(0);
        (await StaffDatabase.ScalarAsync(asB, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
        (await StaffDatabase.ScalarAsync(anonymous, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(Tables))]
    public async Task Given_TwoEstablishments_When_BWritesOnAsRows_Then_NothingIsUpdatedOrDeleted(string table)
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var a = await database.SeedEstablishmentAsync();
        var b = await database.SeedEstablishmentAsync();

        await using var asB = await StaffDatabase.OpenAsync(database.AppConnectionString, b.EstablishmentId);

        (await StaffDatabase.ExecuteAsync(asB, $"UPDATE \"{table}\" SET \"UpdatedAt\" = now() WHERE \"EstablishmentId\" = @id", ("id", a.EstablishmentId))).ShouldBe(0);
        (await StaffDatabase.ExecuteAsync(asB, $"DELETE FROM \"{table}\" WHERE \"EstablishmentId\" = @id", ("id", a.EstablishmentId))).ShouldBe(0);

        await using var asA = await StaffDatabase.OpenAsync(database.AppConnectionString, a.EstablishmentId);
        (await StaffDatabase.ScalarAsync(asA, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ContextOfB_When_InsertingRowsOfA_Then_TheDatabaseRefusesEachTable()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var a = await database.SeedEstablishmentAsync();
        var b = await database.SeedEstablishmentAsync();

        await using var asB = await StaffDatabase.OpenAsync(database.AppConnectionString, b.EstablishmentId);

        var membership = await Should.ThrowAsync<PostgresException>(() => StaffDatabase.ExecuteAsync(
            asB,
            "INSERT INTO \"Memberships\" (\"Id\", \"EstablishmentId\", \"Email\", \"Roles\", \"Status\", \"PendingPractitionerGrant\", \"CreatedAt\") VALUES (@id, @est, 'x@y.ci', '[]', 'Active', false, now())",
            ("id", Guid.NewGuid()), ("est", a.EstablishmentId)));
        membership.SqlState.ShouldBe("42501");

        var act = await Should.ThrowAsync<PostgresException>(() => StaffDatabase.ExecuteAsync(
            asB,
            "INSERT INTO \"Acts\" (\"Id\", \"EstablishmentId\", \"ProfessionalId\", \"Label\", \"DurationMinutes\", \"FeeXof\", \"DepositXof\", \"CmuCovered\", \"OnlineBooking\", \"CreatedAt\") VALUES (@id, @est, @pro, 'x', 30, 0, 0, false, false, now())",
            ("id", Guid.NewGuid()), ("est", a.EstablishmentId), ("pro", Guid.NewGuid())));
        act.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_ReadingThroughEfUnderEachContext_Then_TheGlobalFilterAndTheRlsAgree()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var a = await database.SeedEstablishmentAsync();
        var b = await database.SeedEstablishmentAsync();
        var accessor = new EstablishmentContext();
        await using var context = database.NewAppContext(accessor);

        using (accessor.Use(a.EstablishmentId))
        {
            (await context.Memberships.Select(m => m.Id).ToListAsync()).ShouldBe([a.MembershipId]);
            (await context.Acts.Select(x => x.Id).ToListAsync()).ShouldBe([a.ActId]);
        }

        using (accessor.Use(b.EstablishmentId))
        {
            (await context.Memberships.AnyAsync(m => m.Id == a.MembershipId)).ShouldBeFalse();
            (await context.Acts.AnyAsync(x => x.Id == a.ActId)).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Given_NoContext_When_ReadingTransverseTables_Then_TheyAreVisible()
    {
        var database = await StaffDatabase.CreateAsync(postgres);

        await using var anonymous = await StaffDatabase.OpenAsync(database.AppConnectionString);

        // Les référentiels initiaux (10 professions, 22 spécialités) sont semés par la migration et lisibles sans établissement.
        (await StaffDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"ReferentialProjections\" WHERE \"Kind\" = 'professions'")).ShouldBe(10);
        (await StaffDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"ReferentialProjections\" WHERE \"Kind\" = 'specialties'")).ShouldBe(22);
        (await StaffDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"ReferentialProjections\" WHERE \"Code\" = 'medecin' AND \"RequiresOrderRegistration\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_Memberships_When_SyncingLinks_Then_TheLinkIsVisibleAcrossEstablishments()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var accessor = new EstablishmentContext();
        var professionalId = Guid.NewGuid();

        await using (var context = database.NewAppContext(accessor))
        {
            foreach (var establishment in new[] { Guid.NewGuid(), Guid.NewGuid() })
            {
                var membership = Membership.CreateActive(establishment, professionalId, "pro@example.org", ["establishment_admin"], true, DateTime.UtcNow);
                using (accessor.Use(establishment))
                {
                    context.Memberships.Add(membership);
                    context.MembershipLinks.Add(MembershipLink.From(membership));
                    await context.SaveChangesAsync();
                }
            }
        }

        await using var anonymous = await StaffDatabase.OpenAsync(database.AppConnectionString);
        (await StaffDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"MembershipLinks\" WHERE \"ProfessionalId\" = @id", ("id", professionalId))).ShouldBe(2);
    }
}
