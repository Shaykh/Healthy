using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Agenda;

/// <summary>
/// Isolation par établissement de chaque table de l'agenda (test croisé entre deux établissements, CT-15-011), contrainte d'exclusion des périodes occupées
/// (RG-032, RG-033) et rôle système limité à la vue <c>professional_availability_windows</c> (D5).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AgendaRlsAndConstraintTests(PostgreSqlFixture postgres)
{
    private static readonly string[] RlsTables = ["AvailabilityRules", "Slots", "Acts", "EstablishmentPractitioners", "BookingSettings", "Sites", "NextAvailabilities"];

    private async Task<(AgendaDatabase Database, SeededAgendaEstablishment A, SeededAgendaEstablishment B)> SeedTwoEstablishmentsAsync()
    {
        var database = await AgendaDatabase.CreateAsync(postgres);
        var professional = Guid.NewGuid();
        var a = await database.SeedEstablishmentAsync(professional);
        var b = await database.SeedEstablishmentAsync(professional);

        foreach (var seeded in new[] { a, b })
        {
            var accessor = new EstablishmentContext();
            await using var context = database.NewAppContext(accessor);
            using (accessor.Use(seeded.EstablishmentId))
            {
                context.AvailabilityRules.Add(AvailabilityRule.Create(seeded.EstablishmentId, professional, seeded.SiteId, seeded == a ? 1 : 2, new TimeOnly(8, 0), new TimeOnly(12, 0), [seeded.Act30Id], true, null, null).Value);
                context.Slots.Add(OccupiedSlot.CreateBlock(seeded.EstablishmentId, professional, new DateTime(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc).AddDays(seeded == a ? 0 : 10), new DateTime(2027, 3, 1, 10, 0, 0, DateTimeKind.Utc).AddDays(seeded == a ? 0 : 10), null).Value);
                context.NextAvailabilities.Add(NextAvailability.Create(seeded.EstablishmentId, professional, seeded.SiteId, DateTime.UtcNow.AddDays(1), DateTime.UtcNow));
                await context.SaveChangesAsync();
            }
        }

        return (database, a, b);
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_ReadingEachTableUnderEachContext_Then_OnlyTheOwnRowsAreVisible()
    {
        var (database, a, b) = await SeedTwoEstablishmentsAsync();

        foreach (var table in RlsTables)
        {
            await using var asA = await AgendaDatabase.OpenAsync(database.AppConnectionString, a.EstablishmentId);
            await using var asB = await AgendaDatabase.OpenAsync(database.AppConnectionString, b.EstablishmentId);
            await using var none = await AgendaDatabase.OpenAsync(database.AppConnectionString);

            (await AgendaDatabase.ScalarAsync(asA, $"SELECT count(*) FROM \"{table}\"")).ShouldBeGreaterThan(0, table);
            (await AgendaDatabase.ScalarAsync(asA, $"SELECT count(*) FROM \"{table}\" WHERE \"EstablishmentId\" = @other", ("other", b.EstablishmentId))).ShouldBe(0, table);
            (await AgendaDatabase.ScalarAsync(asB, $"SELECT count(*) FROM \"{table}\" WHERE \"EstablishmentId\" = @other", ("other", a.EstablishmentId))).ShouldBe(0, table);
            (await AgendaDatabase.ScalarAsync(none, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(0, table);
        }
    }

    [Fact]
    public async Task Given_EstablishmentContext_When_InsertingARowOfAnotherEstablishment_Then_TheDatabaseRefusesIt()
    {
        var (database, a, b) = await SeedTwoEstablishmentsAsync();
        await using var asA = await AgendaDatabase.OpenAsync(database.AppConnectionString, a.EstablishmentId);

        var ex = await Should.ThrowAsync<PostgresException>(async () =>
        {
            await using var command = asA.CreateCommand();
            command.CommandText = "INSERT INTO \"Sites\" (\"Id\", \"EstablishmentId\", \"Name\", \"Active\", \"LastEventAt\", \"CreatedAt\", \"UpdatedAt\") VALUES (gen_random_uuid(), @e, 'x', true, now(), now(), now())";
            command.Parameters.AddWithValue("e", b.EstablishmentId);
            await command.ExecuteNonQueryAsync();
        });

        ex.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_ProfessionalStates_When_ReadingWithoutEstablishment_Then_TheTransverseTableIsVisible()
    {
        var (database, _, _) = await SeedTwoEstablishmentsAsync();
        var accessor = new EstablishmentContext();
        await using (var context = database.NewAppContext(accessor))
        {
            var state = ProfessionalState.Create(Guid.NewGuid());
            state.ApplyProfile("Dr Test", DateTime.UtcNow);
            context.ProfessionalStates.Add(state);
            await context.SaveChangesAsync();
        }

        await using var none = await AgendaDatabase.OpenAsync(database.AppConnectionString);
        (await AgendaDatabase.ScalarAsync(none, "SELECT count(*) FROM \"ProfessionalStates\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_TwoEstablishmentsOfThePractitioner_When_BlockingOverlappingPeriods_Then_TheExclusionConstraintRefusesTheSecond()
    {
        var (database, a, b) = await SeedTwoEstablishmentsAsync();
        var start = new DateTime(2027, 4, 5, 8, 0, 0, DateTimeKind.Utc);

        await AddBlockAsync(database, a, start, start.AddHours(2));

        // Chevauchement dans un autre établissement : la RLS masque la période de A, la contrainte la refuse quand même.
        await Should.ThrowAsync<OccupiedPeriodConflictException>(() => AddBlockAsync(database, b, start.AddHours(1), start.AddHours(3)));
        // Période adjacente (demi-ouverte) acceptée ; autre praticien accepté.
        await AddBlockAsync(database, b, start.AddHours(2), start.AddHours(3));
        await AddBlockAsync(database, b, start, start.AddHours(2), Guid.NewGuid());
    }

    private static async Task AddBlockAsync(AgendaDatabase database, SeededAgendaEstablishment seeded, DateTime from, DateTime to, Guid? professionalId = null)
    {
        var accessor = new EstablishmentContext();
        await using var context = database.NewAppContext(accessor);
        using (accessor.Use(seeded.EstablishmentId))
        {
            context.Slots.Add(OccupiedSlot.CreateBlock(seeded.EstablishmentId, professionalId ?? seeded.ProfessionalId, from, to, "test").Value);
            await new AppointmentUnitOfWork(context).SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Given_TheSystemRole_When_ReadingTheWindowsView_Then_ItSeesEveryEstablishmentButNothingElse()
    {
        var (database, a, b) = await SeedTwoEstablishmentsAsync();
        await using var system = await AgendaDatabase.OpenAsync(database.SystemConnectionString);

        (await AgendaDatabase.ScalarAsync(system, "SELECT count(*) FROM professional_availability_windows WHERE \"ProfessionalId\" = @p", ("p", a.ProfessionalId))).ShouldBe(2);
        (await AgendaDatabase.ScalarAsync(system, "SELECT count(DISTINCT \"EstablishmentId\") FROM professional_availability_windows")).ShouldBe(2);

        foreach (var forbidden in new[] { "SELECT \"SiteId\" FROM \"Slots\"", "SELECT \"State\" FROM \"Slots\"", "SELECT \"EstablishmentId\" FROM \"Slots\"", "SELECT count(*) FROM \"Acts\"", "SELECT \"ActLabel\" FROM \"Appointments\"", "SELECT \"CancellationReason\" FROM \"Appointments\"", "SELECT \"ActIds\" FROM \"AvailabilityRules\"", "SELECT count(*) FROM \"ProfessionalStates\"" })
        {
            var ex = await Should.ThrowAsync<PostgresException>(() => AgendaDatabase.ScalarAsync(system, forbidden));
            ex.SqlState.ShouldBe("42501", forbidden);
        }

        var write = await Should.ThrowAsync<PostgresException>(async () =>
        {
            await using var command = system.CreateCommand();
            command.CommandText = "DELETE FROM \"AvailabilityRules\"";
            await command.ExecuteNonQueryAsync();
        });
        write.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_TheWindowsView_When_ListingItsColumns_Then_OnlyTheSevenPlannedColumnsExist()
    {
        var (database, _, _) = await SeedTwoEstablishmentsAsync();
        await using var admin = await AgendaDatabase.OpenAsync(database.AdminConnectionString);
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT column_name FROM information_schema.columns WHERE table_name = 'professional_availability_windows' ORDER BY column_name";
        var columns = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                columns.Add(reader.GetString(0));

        columns.ShouldBe(["EndTime", "EstablishmentId", "ProfessionalId", "StartTime", "ValidFrom", "ValidTo", "Weekday"]);
    }

    [Fact]
    public async Task Given_TheOccupiedPeriodsView_When_ListingItsColumns_Then_OnlyProfessionalStartAndEndExist()
    {
        var (database, _, _) = await SeedTwoEstablishmentsAsync();
        await using var admin = await AgendaDatabase.OpenAsync(database.AdminConnectionString);
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT column_name FROM information_schema.columns WHERE table_name = 'professional_occupied_periods' ORDER BY column_name";
        var columns = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                columns.Add(reader.GetString(0));

        columns.ShouldBe(["End", "ProfessionalId", "Start"]);
    }

    [Fact]
    public async Task Given_TheWindowsReader_When_ListingAPractitioner_Then_PlagesOfAllEstablishmentsComeBack()
    {
        var (database, a, _) = await SeedTwoEstablishmentsAsync();
        var options = new DbContextOptionsBuilder<AppointmentSystemDbContext>().UseNpgsql(database.SystemConnectionString).Options;
        await using var system = new AppointmentSystemDbContext(options);
        var rows = system.ProfessionalAvailabilityWindows.Where(w => w.ProfessionalId == a.ProfessionalId).ToList();

        rows.Count.ShouldBe(2);
        rows.Select(r => r.EstablishmentId).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public async Task Given_TheOccupiedPeriodsView_When_ReadingAPractitioner_Then_PeriodsOfAllEstablishmentsComeBackWithoutAnyOtherData()
    {
        var (database, a, _) = await SeedTwoEstablishmentsAsync();
        var options = new DbContextOptionsBuilder<AppointmentSystemDbContext>().UseNpgsql(database.SystemConnectionString).Options;
        await using var system = new AppointmentSystemDbContext(options);
        var rows = system.ProfessionalOccupiedPeriods.Where(p => p.ProfessionalId == a.ProfessionalId).OrderBy(p => p.Start).ToList();

        rows.Select(r => r.Start).ShouldBe([new DateTime(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc), new DateTime(2027, 3, 11, 8, 0, 0, DateTimeKind.Utc)]);
    }
}
