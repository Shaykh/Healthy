using Healthy.Appointment.Infrastructure.Migrations;
using Healthy.Appointment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>
/// Modèle et migration <c>AddAgenda</c> (itération 15, D1, D3, D5) : toute table d'Appointment est sous RLS sauf une liste figée d'exceptions ; la vue système n'expose que les
/// colonnes prévues ; la contrainte d'exclusion couvre tous les établissements.
/// </summary>
public sealed class AgendaModelAndMigrationTests
{
    /// <summary>
    /// Exceptions à la règle « tables d'Appointment sous RLS » <b>dans la migration AddAgenda seule</b> : l'ancien agrégat (retiré par AddBooking, D1), l'outbox et le store d'idempotence
    /// (techniques, sans donnée métier), et <c>ProfessionalStates</c> (transverse, décision de l'utilisateur du 21/12/2026). Depuis l'itération 16, la liste complète est figée par
    /// <see cref="BookingModelAndMigrationTests"/> ; les tables ajoutées par AddBooking et AddBookingEligibility (liste d'attente, fiches, liens de responsabilité, consentements et profils projetés) sont écartées ici.
    /// </summary>
    private static readonly string[] TablesWithoutRls = ["Appointments", "OutboxMessages", "ProcessedIntegrationMessages", "ProfessionalStates"];

    private static readonly string[] TablesOfBooking = ["WaitlistEntries", "WaitlistOffers", "Listings", "guardianships", "BookingConsents", "BookingProfiles"];

    private static AppointmentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppointmentDbContext>().UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x").Options);

    private static string MigrationSql() => string.Join("\n", new AddAgenda().UpOperations.OfType<SqlOperation>().Select(op => op.Sql));

    [Fact]
    public void Given_Model_When_ListingTables_Then_EveryTableIsUnderRlsExceptTheFrozenList()
    {
        using var context = NewContext();
        var tables = context.Model.GetEntityTypes().Select(type => type.GetTableName()).Where(name => name is not null && !TablesOfBooking.Contains(name)).Distinct().Order(StringComparer.Ordinal).ToList();
        var sql = MigrationSql();

        var withoutRls = tables.Where(table => !sql.Contains($"ALTER TABLE \"{table}\" ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal)).ToList();

        withoutRls.Order(StringComparer.Ordinal).ShouldBe(TablesWithoutRls.Order(StringComparer.Ordinal));
        foreach (var table in tables.Except(TablesWithoutRls))
        {
            sql.ShouldContain($"ALTER TABLE \"{table}\" FORCE ROW LEVEL SECURITY");
            sql.ShouldContain($"CREATE POLICY establishment_isolation ON \"{table}\"");
        }
    }

    [Fact]
    public void Given_Model_When_ListingEntities_Then_EveryEstablishmentScopedEntityHasAnEstablishmentColumn()
    {
        using var context = NewContext();

        foreach (var type in context.Model.GetEntityTypes().Where(t => typeof(Healthy.Shared.Domain.Common.IEstablishmentScoped).IsAssignableFrom(t.ClrType)))
            type.FindProperty("EstablishmentId").ShouldNotBeNull(type.ClrType.Name);
    }

    [Fact]
    public void Given_Migration_When_ReadingTheExclusionConstraint_Then_ItCoversEveryEstablishmentOfAPractitioner()
    {
        var sql = MigrationSql();

        sql.ShouldContain("EXCLUDE USING gist (\"ProfessionalId\" WITH =, tstzrange(\"Start\", \"End\", '[)') WITH &&)");
        sql.Split("EXCLUDE USING gist")[1].Split(';')[0].ShouldNotContain("EstablishmentId");
        new AddAgenda().UpOperations.OfType<AlterDatabaseOperation>().SelectMany(op => op.GetAnnotations()).ShouldContain(a => a.Name.Contains("btree_gist", StringComparison.Ordinal));
    }

    [Fact]
    public void Given_Migration_When_ReadingTheSystemRoleSql_Then_ItIsTwoViewsWithFrozenColumnsAndSelectGrantsOnly()
    {
        var sql = MigrationSql();

        sql.ShouldContain("CREATE VIEW professional_availability_windows WITH (security_invoker = true)");
        sql.ShouldContain("IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_appointment_system')");
        sql.ShouldContain("RAISE WARNING 'healthy_appointment_system is missing"); // REV-15-002 : un rôle absent est signalé, jamais ignoré en silence
        sql.ShouldContain("GRANT SELECT ON professional_availability_windows TO healthy_appointment_system");
        sql.ShouldContain("CREATE VIEW professional_occupied_periods WITH (security_invoker = true)");
        sql.ShouldContain("GRANT SELECT ON professional_occupied_periods TO healthy_appointment_system");
        sql.ShouldContain("CREATE POLICY system_read_occupied ON \"Slots\" FOR SELECT TO healthy_appointment_system");
        sql.ShouldContain("CREATE POLICY system_read_windows ON \"AvailabilityRules\" FOR SELECT TO healthy_appointment_system");
        sql.ShouldNotContain("BYPASSRLS");
        sql.ShouldNotContain("GRANT ALL");
        sql.Split('\n').Where(line => line.Contains("GRANT", StringComparison.Ordinal)).ShouldAllBe(line => line.TrimStart().StartsWith("GRANT SELECT", StringComparison.Ordinal));
        sql.ShouldNotContain("\"ActIds\" ", Case.Sensitive); // la liste des actes ne sort pas par la vue
        sql.Split("GRANT SELECT (")[1].Split(')')[0].Split(',').Select(c => c.Trim().Trim('"')).Order(StringComparer.Ordinal)
            .ShouldBe(["EndTime", "EstablishmentId", "ProfessionalId", "StartTime", "ValidFrom", "ValidTo", "Weekday"]);
        sql.Split("GRANT SELECT (")[2].Split(')')[0].Split(',').Select(c => c.Trim().Trim('"')).Order(StringComparer.Ordinal)
            .ShouldBe(["End", "ProfessionalId", "Start"]); // ni établissement, ni site, ni état, ni motif
        sql.Split("CREATE VIEW professional_occupied_periods")[1].Split(';')[0].ShouldNotContain("EstablishmentId");
    }

    [Fact]
    public void Given_SystemContext_When_ReadingItsModel_Then_ItMapsExactlyTheThreeFrozenViews()
    {
        var options = new DbContextOptionsBuilder<AppointmentSystemDbContext>().UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x").Options;
        using var context = new AppointmentSystemDbContext(options);

        context.Model.GetEntityTypes().Select(type => type.GetViewName()).Order(StringComparer.Ordinal).ShouldBe(["professional_availability_windows", "professional_occupied_periods", "support_patient_appointments"]);
        context.Model.GetEntityTypes().Select(type => type.GetTableName()).Where(name => name is not null).ShouldBeEmpty();
        context.Model.GetEntityTypes().SelectMany(type => type.GetProperties()).Select(property => property.GetColumnName()).Order(StringComparer.Ordinal)
            .ShouldBe(["Code", "End", "EndTime", "EstablishmentId", "PatientId", "ProfessionalDisplayName", "ProfessionalId", "ProfessionalId", "SiteName", "Start", "Start", "StartTime", "Status", "ValidFrom", "ValidTo", "Weekday"]);
    }

    [Fact]
    public void Given_RuleEntity_When_ReadingItsColumns_Then_TypesMatchTheDat()
    {
        using var context = NewContext();
        var rule = context.Model.FindEntityType(typeof(Healthy.Appointment.Domain.Agenda.AvailabilityRule))!;

        rule.FindProperty("ActIds")!.GetColumnType().ShouldBe("uuid[]");
        rule.FindProperty("StartTime")!.GetColumnType().ShouldBe("time");
        context.Model.FindEntityType(typeof(Healthy.Appointment.Domain.Agenda.OccupiedSlot))!.FindProperty("Start")!.GetColumnType().ShouldBe("timestamp with time zone");
        context.Model.FindEntityType(typeof(Healthy.Appointment.Domain.Agenda.NextAvailability))!.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Count == 2);
    }
}
