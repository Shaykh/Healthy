using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Appointment.IntegrationTests.Agenda;

/// <summary>
/// Base <c>HealthyAppointment</c> de test (itération 15) : créée avec <c>btree_gist</c>, migrée par <c>healthy_migrator</c> (propriétaire), puis lue et écrite sous
/// <c>healthy_app</c> (soumis à la RLS) ou <c>healthy_appointment_system</c> (vue seulement).
/// </summary>
public sealed class AgendaDatabase
{
    private AgendaDatabase(string admin)
    {
        AdminConnectionString = admin;
        AppConnectionString = PostgreSqlFixture.ToAppConnectionString(admin);
        SystemConnectionString = PostgreSqlFixture.ToAppointmentSystemConnectionString(admin);
    }

    /// <summary>Superutilisateur du conteneur (hors RLS) : sert aux vérifications, jamais aux services.</summary>
    public string AdminConnectionString { get; }

    /// <summary>Rôle applicatif <c>healthy_app</c>, soumis à la RLS.</summary>
    public string AppConnectionString { get; }

    /// <summary>Rôle système <c>healthy_appointment_system</c>.</summary>
    public string SystemConnectionString { get; }

    /// <summary>Crée la base et applique les migrations réelles sous <c>healthy_migrator</c>.</summary>
    public static async Task<AgendaDatabase> CreateAsync(PostgreSqlFixture postgres)
    {
        var admin = await postgres.CreateAppointmentDatabaseAsync("appointment_agenda_it");
        var options = new DbContextOptionsBuilder<AppointmentDbContext>().UseNpgsql(PostgreSqlFixture.ToMigratorConnectionString(admin)).Options;
        await using (var migrator = new AppointmentDbContext(options))
        {
            await migrator.Database.MigrateAsync();
        }

        return new AgendaDatabase(admin);
    }

    /// <summary>Contexte EF sous <c>healthy_app</c>, branché sur <paramref name="accessor"/> (filtre global et intercepteur de RLS).</summary>
    public AppointmentDbContext NewAppContext(EstablishmentContext accessor)
    {
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseNpgsql(AppConnectionString)
            .AddInterceptors(new EstablishmentRlsConnectionInterceptor(accessor))
            .Options;
        return new AppointmentDbContext(options, accessor);
    }

    /// <summary>
    /// Pose les projections d'un établissement (site actif, appartenance de praticien, deux actes de 30 et 45 minutes réservables en ligne, paramètres) pour
    /// <paramref name="professionalId"/>, sous le contexte de cet établissement.
    /// </summary>
    public async Task<SeededAgendaEstablishment> SeedEstablishmentAsync(Guid professionalId, int horizonDays = 60, int noticeHours = 2, Guid? establishmentId = null)
    {
        var establishment = establishmentId ?? Guid.NewGuid();
        var accessor = new EstablishmentContext();
        await using var context = NewAppContext(accessor);
        var now = DateTime.UtcNow;
        var site = AgendaSite.Create(Guid.NewGuid(), establishment, "Cabinet", true, now);
        var act30 = AgendaAct.Create(Guid.NewGuid(), establishment, professionalId, "Consultation", 30, true, false, now);
        var act45 = AgendaAct.Create(Guid.NewGuid(), establishment, professionalId, "Bilan", 45, true, false, now);

        using (accessor.Use(establishment))
        {
            context.Sites.Add(site);
            context.Acts.AddRange(act30, act45);
            context.EstablishmentPractitioners.Add(AgendaPractitioner.Create(Guid.NewGuid(), establishment, professionalId, ["practitioner"], "active", now));
            context.BookingSettings.Add(BookingSettings.Create(establishment, horizonDays, noticeHours, 1));
            // Fiches publiées (D8) : sans elles ni les créneaux ni la réservation ne sont servis.
            if (await context.Listings.FindAsync(ListingEntry.ProfessionalKind, professionalId) is null)
                context.Listings.Add(new ListingEntry { Kind = ListingEntry.ProfessionalKind, TargetId = professionalId, DisplayName = "Dr Test", Published = true, LastEventAt = now });
            context.Listings.Add(new ListingEntry { Kind = ListingEntry.EstablishmentKind, TargetId = establishment, DisplayName = "Cabinet Test", Published = true, LastEventAt = now });
            await context.SaveChangesAsync();
        }

        return new SeededAgendaEstablishment(establishment, site.Id, act30.Id, act45.Id, professionalId);
    }

    /// <summary>Pose pour un patient un consentement en vigueur et un profil complet (projections des contrôles de réservation) ; sans effet s'ils existent déjà.</summary>
    public async Task AllowPatientAsync(Guid patientId)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO "BookingConsents" ("ConsentId", "PatientId", "Revoked") VALUES (@id, @id, false) ON CONFLICT DO NOTHING;
            INSERT INTO "BookingProfiles" ("PatientId", "MissingFields", "Erased", "LastEventAt") VALUES (@id, '{}', false, now()) ON CONFLICT DO NOTHING;
            """;
        command.Parameters.AddWithValue("id", patientId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Ouvre une connexion brute sous <paramref name="connectionString"/> et positionne <c>app.establishment_id</c> (ou le vide si <see langword="null"/>).</summary>
    public static async Task<NpgsqlConnection> OpenAsync(string connectionString, Guid? establishmentId = null)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.establishment_id', @id, false)";
        command.Parameters.AddWithValue("id", establishmentId?.ToString() ?? string.Empty);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    /// <summary>Exécute une requête scalaire entière.</summary>
    public static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }
}

/// <summary>Identifiants des projections posées par <see cref="AgendaDatabase.SeedEstablishmentAsync"/>.</summary>
public sealed record SeededAgendaEstablishment(Guid EstablishmentId, Guid SiteId, Guid Act30Id, Guid Act45Id, Guid ProfessionalId);
