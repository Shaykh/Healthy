using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Infrastructure.Migrations;
using Healthy.Appointment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>Modèle et migration <c>AddBooking</c> (itération 16, D1, D4, D12, V13) : rendez-vous sous double RLS, liste d'attente sous RLS patient et portée système, fiches et liens de responsabilité hors RLS (exceptions figées).</summary>
public sealed class BookingModelAndMigrationTests
{
    private static AppointmentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppointmentDbContext>().UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x").Options);

    private static string Sql() => string.Join("\n", new AddBooking().UpOperations.OfType<SqlOperation>().Select(op => op.Sql));

    [Fact]
    public void Given_Migration_When_ReadingAppointmentsPolicies_Then_EstablishmentAndPatientPoliciesWithGuardians()
    {
        var sql = Sql();

        sql.ShouldContain("CREATE POLICY establishment_isolation ON \"Appointments\"");
        sql.ShouldContain("CREATE POLICY patient_isolation ON \"Appointments\"");
        sql.ShouldContain("FROM guardianships g WHERE g.dependent_patient_id = \"Appointments\".\"PatientId\"");
        sql.ShouldContain("ALTER TABLE \"Appointments\" FORCE ROW LEVEL SECURITY");
    }

    [Fact]
    public void Given_Migration_When_ReadingWaitlistPolicies_Then_PatientRlsAndNamedSystemScope()
    {
        var sql = Sql();

        foreach (var table in new[] { "WaitlistEntries", "WaitlistOffers" })
        {
            sql.ShouldContain($"CREATE POLICY patient_isolation ON \"{table}\"");
            sql.ShouldContain($"ALTER TABLE \"{table}\" FORCE ROW LEVEL SECURITY");
            sql.ShouldContain($"CREATE POLICY appointment_system_access ON \"{table}\"");
        }

        sql.ShouldContain("current_setting('app.appointment_system', true) = 'on'");
        sql.ShouldNotContain("BYPASSRLS");
    }

    [Fact]
    public void Given_Migration_When_ReadingAppointmentsPolicies_Then_TheSystemScopeOnlyReadsThem()
    {
        // D10 : la suspension d'un praticien retrouve les établissements de ses rendez-vous à venir par la portée système, en lecture seule (l'annulation se fait sous chaque établissement).
        var sql = Sql();

        sql.ShouldContain("CREATE POLICY appointment_system_read ON \"Appointments\"");
        sql.ShouldContain("FOR SELECT");
        sql.ShouldNotContain("CREATE POLICY appointment_system_access ON \"Appointments\"");
    }

    [Fact]
    public void Given_Migration_When_ReadingPatientOverlapConstraint_Then_PartialExclusionOnActiveStatusesOnly()
    {
        var sql = Sql();
        var expectedStatuses = string.Join(", ", AppointmentStatusRules.ActiveWire.Select(s => $"'{s}'"));

        sql.ShouldContain("appointments_patient_no_overlap");
        sql.ShouldContain("EXCLUDE USING gist (\"PatientId\" WITH =, tstzrange(\"Start\", \"End\", '[)') WITH &&)");
        sql.ShouldContain($"WHERE (\"Status\" IN ({expectedStatuses}))");
        sql.Split("appointments_patient_no_overlap")[1].Split(';')[0].ShouldNotContain("EstablishmentId");
    }

    [Fact]
    public void Given_Migration_When_ReadingOperations_Then_OldAppointmentsTableDroppedBeforeTheNewOne()
    {
        var operations = new AddBooking().UpOperations;
        var dropIndex = operations.ToList().FindIndex(op => op is DropTableOperation { Name: "Appointments" });
        var createIndex = operations.ToList().FindIndex(op => op is CreateTableOperation { Name: "Appointments" });

        dropIndex.ShouldBeGreaterThanOrEqualTo(0);
        createIndex.ShouldBeGreaterThan(dropIndex);
        operations.OfType<CreateTableOperation>().Select(op => op.Name).ShouldContain("WaitlistEntries");
        operations.OfType<CreateTableOperation>().Select(op => op.Name).ShouldContain("WaitlistOffers");
        operations.OfType<CreateTableOperation>().Select(op => op.Name).ShouldContain("Listings");
        operations.OfType<CreateTableOperation>().Select(op => op.Name).ShouldContain("guardianships");
    }

    [Fact]
    public void Given_Model_When_ReadingAppointmentsEntity_Then_NoOldColumnsAndCancellationReasonBounded()
    {
        using var context = NewContext();
        var entity = context.Model.FindEntityType(typeof(AppointmentAggregate))!;

        entity.FindProperty("EstablishmentId").ShouldNotBeNull();
        entity.FindProperty("PatientId")!.GetColumnName().ShouldBe("PatientId");
        entity.FindProperty("CancellationReason")!.GetMaxLength().ShouldBe(500);
        entity.FindProperty("Status")!.GetMaxLength().ShouldBe(32);
        entity.GetProperties().Select(p => p.Name).ShouldNotContain("Notes");
        entity.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Single().Name == "Code");
    }

    [Fact]
    public void Given_Model_When_ReadingWaitlistEntries_Then_OneActiveEntryPerPatientAndPractitionerByPartialUniqueIndex()
    {
        using var context = NewContext();
        var entity = context.Model.FindEntityType(typeof(WaitlistEntry))!;

        var index = entity.GetIndexes().Single(i => i.IsUnique);
        index.Properties.Select(p => p.Name).ShouldBe(["PatientId", "ProfessionalId"]);
        index.GetFilter().ShouldBe("\"Status\" = 'active'");
        entity.FindProperty("EstablishmentId").ShouldBeNull();
        context.Model.FindEntityType(typeof(WaitlistOffer))!.FindProperty("SlotEstablishmentId").ShouldNotBeNull();
    }

    [Fact]
    public void Given_Model_When_ListingTables_Then_OnlyTheFrozenExceptionsHaveNoRls()
    {
        using var context = NewContext();
        var tables = context.Model.GetEntityTypes().Select(t => t.GetTableName()).Where(n => n is not null).Distinct().ToList();
        var sql = string.Join("\n", new AddAgenda().UpOperations.Concat(new AddBooking().UpOperations).OfType<SqlOperation>().Select(op => op.Sql));

        var withoutRls = tables.Where(t => !sql.Contains($"ALTER TABLE \"{t}\" ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();

        // Exceptions figées : technique (outbox, idempotence), transverse (ProfessionalStates, décision du 21/12/2026), publiques (Listings, D8) et projection des liens de
        // responsabilité (guardianships, comme dans Compliance : la politique patient la lit, la mettre sous RLS créerait une dépendance circulaire ; écart à V13 à valider).
        // BookingConsents et BookingProfiles (AddBookingEligibility) : identifiants et noms de champs seulement, alimentés par des consommateurs sans contexte patient ni établissement,
        // lus par les seuls gestionnaires de réservation et exposés par aucune route.
        withoutRls.ShouldBe(["BookingConsents", "BookingProfiles", "Listings", "OutboxMessages", "ProcessedIntegrationMessages", "ProfessionalStates", "guardianships"]);
    }

    [Fact]
    public void Given_EligibilityMigration_When_ReadingOperations_Then_OnlyIdentifiersAndFieldNames()
    {
        var tables = new AddBookingEligibility().UpOperations.OfType<CreateTableOperation>().ToDictionary(op => op.Name, op => op.Columns.Select(c => c.Name).Order(StringComparer.Ordinal).ToList());

        tables.Keys.Order(StringComparer.Ordinal).ShouldBe(["BookingConsents", "BookingProfiles"]);
        tables["BookingConsents"].ShouldBe(["ConsentId", "PatientId", "Revoked"]);
        tables["BookingProfiles"].ShouldBe(["Erased", "LastEventAt", "MissingFields", "PatientId"]);
    }

    [Fact]
    public void Given_PostgresExclusionViolations_When_Translating_Then_TheConstraintNameDecidesTheException()
    {
        static DbUpdateException Violation(string constraint) =>
            new("x", new PostgresException("conflict", "ERROR", "ERROR", "23P01", constraintName: constraint));

        AppointmentUnitOfWork.Translate(Violation("slots_no_overlap")).ShouldBeOfType<Healthy.Appointment.Domain.Repositories.OccupiedPeriodConflictException>();
        AppointmentUnitOfWork.Translate(Violation("appointments_patient_no_overlap")).ShouldBeOfType<Healthy.Appointment.Domain.Repositories.PatientPeriodConflictException>();
        AppointmentUnitOfWork.Translate(new DbUpdateException("x", new PostgresException("other", "ERROR", "ERROR", "23505"))).ShouldBeNull();
    }
}
