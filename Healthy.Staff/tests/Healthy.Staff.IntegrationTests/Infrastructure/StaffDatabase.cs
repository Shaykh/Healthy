using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Healthy.Staff.Domain;
using Healthy.Staff.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Staff.IntegrationTests.Infrastructure;

/// <summary>
/// Base <c>HealthyStaff</c> de test : migrée par <c>healthy_migrator</c> (propriétaire, comme en production), puis lue et écrite sous <c>healthy_app</c> (soumis à la RLS).
/// </summary>
public sealed class StaffDatabase
{
    private StaffDatabase(string admin)
    {
        AdminConnectionString = admin;
        AppConnectionString = PostgreSqlFixture.ToAppConnectionString(admin);
    }

    /// <summary>Superutilisateur du conteneur (hors RLS) : sert aux vérifications, jamais aux services.</summary>
    public string AdminConnectionString { get; }

    /// <summary>Rôle applicatif <c>healthy_app</c>, soumis à la RLS.</summary>
    public string AppConnectionString { get; }

    /// <summary>Crée la base et applique les migrations réelles (dont les référentiels initiaux) sous <c>healthy_migrator</c>.</summary>
    public static async Task<StaffDatabase> CreateAsync(PostgreSqlFixture postgres)
    {
        var admin = await postgres.CreateDatabaseAsync("staff_platform_it");
        var options = new DbContextOptionsBuilder<StaffDbContext>().UseNpgsql(PostgreSqlFixture.ToMigratorConnectionString(admin)).Options;
        await using (var migrator = new StaffDbContext(options))
        {
            await migrator.Database.MigrateAsync();
        }

        return new StaffDatabase(admin);
    }

    /// <summary>Contexte EF sous <c>healthy_app</c>, branché sur <paramref name="accessor"/> (filtre global et intercepteur de RLS).</summary>
    public StaffDbContext NewAppContext(EstablishmentContext accessor)
    {
        var options = new DbContextOptionsBuilder<StaffDbContext>()
            .UseNpgsql(AppConnectionString)
            .AddInterceptors(new EstablishmentRlsConnectionInterceptor(accessor))
            .Options;
        return new StaffDbContext(options, accessor);
    }

    /// <summary>Crée une appartenance et un acte pour l'établissement donné, sous son contexte, et renvoie leurs identifiants.</summary>
    public async Task<SeededEstablishment> SeedEstablishmentAsync()
    {
        var establishmentId = Guid.NewGuid();
        var professionalId = Guid.NewGuid();
        var accessor = new EstablishmentContext();
        await using var context = NewAppContext(accessor);
        var membership = Membership.CreateActive(establishmentId, professionalId, "admin@example.org", ["establishment_admin"], false, DateTime.UtcNow);
        var act = Act.Create(establishmentId, professionalId, "Consultation", 30, 5000, 0, false, true).Value;

        using (accessor.Use(establishmentId))
        {
            context.Memberships.Add(membership);
            context.Acts.Add(act);
            await context.SaveChangesAsync();
        }

        return new SeededEstablishment(establishmentId, membership.Id, act.Id, professionalId);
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

    /// <summary>Exécute une commande et renvoie le nombre de lignes touchées.</summary>
    public static async Task<int> ExecuteAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return await command.ExecuteNonQueryAsync();
    }
}

/// <summary>Identifiants des lignes créées par <see cref="StaffDatabase.SeedEstablishmentAsync"/>.</summary>
public sealed record SeededEstablishment(Guid EstablishmentId, Guid MembershipId, Guid ActId, Guid ProfessionalId);
