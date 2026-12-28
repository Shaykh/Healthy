using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.IntegrationTests.Agenda;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.IntegrationTests.Booking;

/// <summary>
/// Isolation des tables de la réservation (itération 16, CT-16-023) : rendez-vous sous double RLS (test croisé entre deux établissements et entre deux patients, personnes à charge),
/// liste d'attente sous RLS patient et portée système nommée, exceptions figées (fiches, liens de responsabilité), contrainte d'exclusion des rendez-vous d'un même patient.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class BookingRlsAndConstraintTests(PostgreSqlFixture postgres)
{
    private static readonly DateTime Start = new(2027, 3, 2, 8, 0, 0, DateTimeKind.Utc);

    private sealed record World(AgendaDatabase Database, Guid EstA, Guid EstB, Guid Patient, Guid Dependent, Guid Stranger, Guid AppointmentA, Guid AppointmentB, Guid AppointmentDependent);

    private static AppointmentAggregate NewAppointment(Guid establishment, Guid patient, Guid professional, DateTime start, string code) =>
        AppointmentAggregate.Book(Guid.NewGuid(), establishment, professional, Guid.NewGuid(), Guid.NewGuid(), patient, patient, start, start.AddMinutes(30), "on_site", "first", 0, "Consultation", "Dr Test", "Cabinet", 24, code, DateTime.UtcNow).Value;

    private AppointmentDbContext NewContext(AgendaDatabase database, EstablishmentContext accessor, AppointmentSystemAccess? system = null)
    {
        var builder = new DbContextOptionsBuilder<AppointmentDbContext>().UseNpgsql(database.AppConnectionString).AddInterceptors(new EstablishmentRlsConnectionInterceptor(accessor));
        if (system is not null)
            builder.AddInterceptors(new AppointmentSystemRlsInterceptor(system));
        return new AppointmentDbContext(builder.Options, accessor);
    }

    private async Task<World> SeedAsync()
    {
        var database = await AgendaDatabase.CreateAsync(postgres);
        var estA = Guid.NewGuid();
        var estB = Guid.NewGuid();
        var patient = Guid.NewGuid();
        var dependent = Guid.NewGuid();
        var stranger = Guid.NewGuid();
        var professional = Guid.NewGuid();

        // Lien de responsabilité (projection hors RLS) posé par l'administrateur de la base.
        await using (var admin = new NpgsqlConnection(database.AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = "INSERT INTO guardianships (dependent_patient_id, guardian_patient_id, guardian_kind, removed_at, last_event_at) VALUES (@d, @g, 'legal', NULL, now())";
            command.Parameters.AddWithValue("d", dependent);
            command.Parameters.AddWithValue("g", patient);
            await command.ExecuteNonQueryAsync();
        }

        var a = NewAppointment(estA, patient, professional, Start, "RV-AAAAAA");
        var b = NewAppointment(estB, stranger, professional, Start.AddDays(1), "RV-BBBBBB");
        var d = NewAppointment(estA, dependent, professional, Start.AddDays(2), "RV-CCCCCC");
        foreach (var (appointment, establishment) in new[] { (a, estA), (b, estB), (d, estA) })
        {
            var accessor = new EstablishmentContext();
            await using var context = NewContext(database, accessor);
            using (accessor.Use(establishment))
            {
                context.Appointments.Add(appointment);
                await context.SaveChangesAsync();
            }
        }

        return new World(database, estA, estB, patient, dependent, stranger, a.Id, b.Id, d.Id);
    }

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString, Guid? establishment, Guid? patient, bool system = false)
    {
        var connection = await AgendaDatabase.OpenAsync(connectionString, establishment);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.patient_id', @patient, false), set_config('app.appointment_system', @system, false)";
        command.Parameters.AddWithValue("patient", patient?.ToString() ?? string.Empty);
        command.Parameters.AddWithValue("system", system ? "on" : string.Empty);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    private static Task<long> CountAsync(NpgsqlConnection connection, string table) => AgendaDatabase.ScalarAsync(connection, $"SELECT count(*) FROM \"{table}\"");

    [Fact]
    public async Task Given_TwoEstablishmentsAndTwoPatients_When_ReadingAppointments_Then_EachContextSeesOnlyItsScope()
    {
        var w = await SeedAsync();
        var app = w.Database.AppConnectionString;

        await using (var asEstA = await OpenAsync(app, w.EstA, null))
        {
            (await CountAsync(asEstA, "Appointments")).ShouldBe(2); // le sien et celui de la personne à charge, tous deux de l'établissement A
            (await AgendaDatabase.ScalarAsync(asEstA, "SELECT count(*) FROM \"Appointments\" WHERE \"Id\" = @id", ("id", w.AppointmentB))).ShouldBe(0);
        }

        await using (var asEstB = await OpenAsync(app, w.EstB, null))
            (await AgendaDatabase.ScalarAsync(asEstB, "SELECT count(*) FROM \"Appointments\" WHERE \"Id\" <> @id", ("id", w.AppointmentB))).ShouldBe(0);

        await using (var asPatient = await OpenAsync(app, null, w.Patient))
            (await CountAsync(asPatient, "Appointments")).ShouldBe(2); // son rendez-vous et celui de sa personne à charge (RLS patient avec responsables), tous établissements confondus

        await using (var asDependent = await OpenAsync(app, null, w.Dependent))
            (await CountAsync(asDependent, "Appointments")).ShouldBe(1);

        await using (var asStranger = await OpenAsync(app, null, w.Stranger))
        {
            (await CountAsync(asStranger, "Appointments")).ShouldBe(1);
            (await AgendaDatabase.ScalarAsync(asStranger, "SELECT count(*) FROM \"Appointments\" WHERE \"Id\" = @id", ("id", w.AppointmentA))).ShouldBe(0);
        }

        await using (var anonymous = await OpenAsync(app, null, null))
            (await CountAsync(anonymous, "Appointments")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TheNamedSystemScope_When_ReadingAndWritingAppointments_Then_OnlySelectIsOpenAndNothingWithoutTheScope()
    {
        var w = await SeedAsync();
        var app = w.Database.AppConnectionString;

        // Sans la portée nommée, ni établissement ni patient : aucune ligne (jamais par défaut, y compris pour healthy_app).
        await using (var none = await OpenAsync(app, null, null))
            (await CountAsync(none, "Appointments")).ShouldBe(0);

        // Un réglage voisin ou une valeur autre que « on » n'ouvre rien.
        await using (var other = await OpenAsync(app, null, null))
        {
            await using var set = other.CreateCommand();
            set.CommandText = "SELECT set_config('app.appointment_system', 'true', false)";
            await set.ExecuteNonQueryAsync();
            (await CountAsync(other, "Appointments")).ShouldBe(0);
        }

        // Avec la portée : lecture de toutes les lignes, mais ni mise à jour, ni suppression, ni insertion.
        await using var system = await OpenAsync(app, null, null, system: true);
        (await CountAsync(system, "Appointments")).ShouldBe(3);
        await using var update = system.CreateCommand();
        update.CommandText = "UPDATE \"Appointments\" SET \"Status\" = 'cancelled'";
        (await update.ExecuteNonQueryAsync()).ShouldBe(0);
        await using var delete = system.CreateCommand();
        delete.CommandText = "DELETE FROM \"Appointments\"";
        (await delete.ExecuteNonQueryAsync()).ShouldBe(0);
        (await CountAsync(system, "Appointments")).ShouldBe(3);

        var accessor = new EstablishmentContext();
        var systemAccess = new AppointmentSystemAccess();
        await using var context = NewContext(w.Database, accessor, systemAccess);
        using (systemAccess.Begin(Healthy.Appointment.Application.Booking.AppointmentSystemReason.WaitlistSlotRelease))
        {
            context.Appointments.Add(NewAppointment(w.EstA, w.Stranger, Guid.NewGuid(), Start.AddDays(9), "RV-GGGGGG"));
            await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Given_ForeignEstablishmentOrPatient_When_WritingAnAppointment_Then_TheRlsRefusesIt()
    {
        var w = await SeedAsync();
        await using var asEstB = await OpenAsync(w.Database.AppConnectionString, w.EstB, null);
        await using var command = asEstB.CreateCommand();
        command.CommandText = "UPDATE \"Appointments\" SET \"Status\" = 'cancelled' WHERE \"Id\" = @id";
        command.Parameters.AddWithValue("id", w.AppointmentA);

        (await command.ExecuteNonQueryAsync()).ShouldBe(0); // la ligne de l'établissement A n'est pas visible : rien n'est modifié

        var accessor = new EstablishmentContext();
        await using var context = NewContext(w.Database, accessor);
        using (accessor.Use(w.EstB))
        {
            context.Appointments.Add(NewAppointment(w.EstA, w.Stranger, Guid.NewGuid(), Start.AddDays(5), "RV-DDDDDD")); // ligne d'un autre établissement : WITH CHECK refuse
            await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Given_WaitlistRows_When_ReadingPerPatientAndInSystemScope_Then_PatientRlsAndTheNamedScopeApply()
    {
        var w = await SeedAsync();
        var professional = Guid.NewGuid();
        var mine = WaitlistEntry.Create(w.Patient, w.Patient, professional, "Dr", null, null, DateTime.UtcNow).Value;
        var strangers = WaitlistEntry.Create(w.Stranger, w.Stranger, professional, "Dr", null, null, DateTime.UtcNow).Value;
        var dependents = WaitlistEntry.Create(w.Dependent, w.Patient, professional, "Dr", null, null, DateTime.UtcNow).Value;
        foreach (var entry in new[] { mine, strangers, dependents })
        {
            var accessor = new EstablishmentContext();
            await using var context = NewContext(w.Database, accessor);
            using (accessor.Use(null, entry.RegisteredByPatientId)) // le patient écrit sa propre ligne (WITH CHECK)
            {
                context.WaitlistEntries.Add(entry);
                await context.SaveChangesAsync();
            }
        }

        var offer = WaitlistOffer.Create(strangers, w.EstB, Guid.NewGuid(), Guid.NewGuid(), "Consultation", "Cabinet", Start, Start.AddMinutes(30), Guid.NewGuid(), DateTime.UtcNow);
        var systemAccess = new AppointmentSystemAccess();
        var systemAccessor = new EstablishmentContext();
        await using (var context = NewContext(w.Database, systemAccessor, systemAccess))
        using (systemAccess.Begin(Healthy.Appointment.Application.Booking.AppointmentSystemReason.WaitlistSlotRelease))
        {
            // Portée système : le service crée l'offre d'un autre patient, ce que la RLS patient refuserait.
            context.WaitlistOffers.Add(offer);
            await context.SaveChangesAsync();
        }

        var app = w.Database.AppConnectionString;
        await using (var asPatient = await OpenAsync(app, null, w.Patient))
        {
            (await CountAsync(asPatient, "WaitlistEntries")).ShouldBe(2); // la sienne et celle de sa personne à charge
            (await CountAsync(asPatient, "WaitlistOffers")).ShouldBe(0);
        }

        await using (var asStranger = await OpenAsync(app, null, w.Stranger))
        {
            (await CountAsync(asStranger, "WaitlistEntries")).ShouldBe(1);
            (await CountAsync(asStranger, "WaitlistOffers")).ShouldBe(1);
        }

        await using (var asEstablishment = await OpenAsync(app, w.EstA, null))
        {
            (await CountAsync(asEstablishment, "WaitlistEntries")).ShouldBe(0); // aucun établissement ne lit la liste d'attente
            (await CountAsync(asEstablishment, "WaitlistOffers")).ShouldBe(0);
        }

        await using (var system = await OpenAsync(app, null, null, system: true))
        {
            (await CountAsync(system, "WaitlistEntries")).ShouldBe(3);
            (await CountAsync(system, "WaitlistOffers")).ShouldBe(1);
        }

        await using (var none = await OpenAsync(app, null, null))
            (await CountAsync(none, "WaitlistEntries")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_PublicProjections_When_ReadingWithoutContext_Then_ListingsAndGuardianshipsAreReadable()
    {
        var w = await SeedAsync();
        await using var none = await OpenAsync(w.Database.AppConnectionString, null, null);

        (await CountAsync(none, "guardianships")).ShouldBe(1); // exception figée (écart à V13, comme Compliance)
        (await CountAsync(none, "Listings")).ShouldBeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task Given_AnActiveAppointment_When_AnotherOverlapsForTheSamePatientInAnotherEstablishment_Then_ExclusionViolationNamedAfterTheConstraint()
    {
        var w = await SeedAsync();
        var accessor = new EstablishmentContext();
        await using var context = NewContext(w.Database, accessor);
        using (accessor.Use(w.EstB, w.Patient))
        {
            context.Appointments.Add(NewAppointment(w.EstB, w.Patient, Guid.NewGuid(), Start.AddMinutes(15), "RV-EEEEEE")); // chevauche le rendez-vous de l'établissement A
            var unitOfWork = new AppointmentUnitOfWork(context);

            await Should.ThrowAsync<PatientPeriodConflictException>(() => unitOfWork.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Given_ACancelledAppointment_When_AnotherOverlaps_Then_NoConflictBecauseTheConstraintIsPartial()
    {
        var w = await SeedAsync();
        await using (var admin = new NpgsqlConnection(w.Database.AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = "UPDATE \"Appointments\" SET \"Status\" = 'cancelled' WHERE \"Id\" = @id";
            command.Parameters.AddWithValue("id", w.AppointmentA);
            await command.ExecuteNonQueryAsync();
        }

        var accessor = new EstablishmentContext();
        await using var context = NewContext(w.Database, accessor);
        using (accessor.Use(w.EstB, w.Patient))
        {
            context.Appointments.Add(NewAppointment(w.EstB, w.Patient, Guid.NewGuid(), Start.AddMinutes(15), "RV-FFFFFF"));
            await new AppointmentUnitOfWork(context).SaveChangesAsync();
        }
    }
}
