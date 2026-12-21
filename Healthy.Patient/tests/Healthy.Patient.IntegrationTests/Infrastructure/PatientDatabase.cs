using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Patient.IntegrationTests.Infrastructure;

/// <summary>
/// Base <c>HealthyPatient</c> de test : migrée par <c>healthy_migrator</c> (propriétaire, comme en production), puis lue et écrite sous <c>healthy_app</c> (soumis à la RLS).
/// Les contrôles bruts passent par SQL, donc par la seule RLS.
/// </summary>
public sealed class PatientDatabase
{
    private PatientDatabase(string admin)
    {
        AdminConnectionString = admin;
        AppConnectionString = PostgreSqlFixture.ToAppConnectionString(admin);
    }

    /// <summary>Superutilisateur du conteneur (hors RLS) : sert aux préparations et vérifications, jamais aux services.</summary>
    public string AdminConnectionString { get; }

    /// <summary>Rôle applicatif <c>healthy_app</c>, soumis à la RLS.</summary>
    public string AppConnectionString { get; }

    /// <summary>Crée la base et applique les migrations réelles sous <c>healthy_migrator</c>.</summary>
    public static async Task<PatientDatabase> CreateAsync(PostgreSqlFixture postgres)
    {
        var admin = await postgres.CreateDatabaseAsync("patient_accounts_it");
        var options = new DbContextOptionsBuilder<PatientDbContext>().UseNpgsql(PostgreSqlFixture.ToMigratorConnectionString(admin)).Options;
        await using (var migrator = new PatientDbContext(options))
        {
            await migrator.Database.MigrateAsync();
        }

        return new PatientDatabase(admin);
    }

    /// <summary>Insère un patient hors RLS (titulaire de compte, identité <c>sub</c> = son identifiant, sauf <paramref name="withAccount"/> faux : personne à charge sans compte) et renvoie son identifiant.</summary>
    public async Task<Guid> SeedPatientAsync(string? phone = null, string status = "Active", bool withAccount = true, string? number = null)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenAsync(AdminConnectionString);
        await ExecuteAsync(
            connection,
            "INSERT INTO \"Patients\" (\"Id\", \"FirstName\", \"LastName\", \"DateOfBirth\", \"PhoneNumber\", \"PatientNumber\", \"CreatedAt\", \"UpdatedAt\", \"Status\", \"KeycloakUserId\") VALUES (@id, 'Awa', 'Test', DATE '1990-01-01', @phone, @number, now(), now(), @status, @kc)",
            ("id", id), ("phone", (object?)phone ?? DBNull.Value), ("number", number ?? "P-" + id.ToString("N")[..12]), ("status", status), ("kc", withAccount ? (object)id.ToString() : DBNull.Value));
        return id;
    }

    /// <summary>Insère une couverture hors RLS.</summary>
    public async Task<Guid> SeedCoverageAsync(Guid patientId)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenAsync(AdminConnectionString);
        await ExecuteAsync(connection, "INSERT INTO \"Coverages\" (\"Id\", \"PatientId\", \"Kind\", \"Number\") VALUES (@id, @p, 'cmu', 'N-1')", ("id", id), ("p", patientId));
        return id;
    }

    /// <summary>Insère une demande de suppression ouverte hors RLS.</summary>
    public async Task<Guid> SeedDeletionRequestAsync(Guid patientId, DateTime? effectiveAt = null)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenAsync(AdminConnectionString);
        await ExecuteAsync(
            connection,
            "INSERT INTO \"DeletionRequests\" (\"Id\", \"PatientId\", \"RequestedAt\", \"EffectiveAt\") VALUES (@id, @p, now(), @eff)",
            ("id", id), ("p", patientId), ("eff", effectiveAt ?? DateTime.UtcNow.AddDays(30)));
        return id;
    }

    /// <summary>Insère une ligne de la projection <c>directory_listings</c> (publique, sans RLS) hors contexte.</summary>
    public async Task SeedListingAsync(string kind, Guid targetId, string displayName, bool published = true)
    {
        await using var connection = await OpenAsync(AdminConnectionString);
        await ExecuteAsync(
            connection,
            "INSERT INTO directory_listings (\"TargetKind\", \"TargetId\", \"DisplayName\", \"Published\", \"UpdatedAt\") VALUES (@k, @t, @n, @p, now()) ON CONFLICT DO NOTHING",
            ("k", kind), ("t", targetId), ("n", displayName), ("p", published));
    }

    /// <summary>Insère un favori hors RLS.</summary>
    public async Task<Guid> SeedFavoriteAsync(Guid patientId, string kind = "professional", Guid? targetId = null)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenAsync(AdminConnectionString);
        await ExecuteAsync(
            connection,
            "INSERT INTO favorites (\"Id\", \"PatientId\", \"TargetKind\", \"TargetId\", \"CreatedAt\") VALUES (@id, @p, @k, @t, now())",
            ("id", id), ("p", patientId), ("k", kind), ("t", targetId ?? Guid.NewGuid()));
        return id;
    }

    /// <summary>Insère un lien proche-personne à charge hors RLS.</summary>
    public async Task<Guid> SeedDependencyAsync(Guid guardianId, Guid dependentId, bool legalRepresentative = true)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenAsync(AdminConnectionString);
        await ExecuteAsync(
            connection,
            "INSERT INTO \"Dependencies\" (\"Id\", \"GuardianPatientId\", \"DependentPatientId\", \"Relationship\", \"LegalRepresentative\", \"CreatedAt\") VALUES (@id, @g, @d, 'parent', @lr, now())",
            ("id", id), ("g", guardianId), ("d", dependentId), ("lr", legalRepresentative));
        return id;
    }

    /// <summary>Charges utiles (JSON) des messages de l'outbox pour une routing key, hors RLS.</summary>
    public async Task<IReadOnlyList<string>> OutboxPayloadsAsync(string routingKey)
    {
        var payloads = new List<string>();
        await using var connection = await OpenAsync(AdminConnectionString);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = @k ORDER BY \"CreatedAtUtc\"";
        command.Parameters.AddWithValue("k", routingKey);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            payloads.Add(reader.GetString(0));
        return payloads;
    }

    /// <summary>Exécute une requête scalaire entière hors RLS.</summary>
    public async Task<long> AdminScalarAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(AdminConnectionString);
        return await ScalarAsync(connection, sql, parameters);
    }

    /// <summary>
    /// Ouvre une connexion brute sous <paramref name="connectionString"/> et positionne <c>app.patient_id</c>, <c>app.keycloak_user_id</c> (le <c>sub</c>) et <c>app.patient_system</c> (<c>on</c> si <paramref name="system"/>) ;
    /// le vide quand la valeur est absente.
    /// </summary>
    public static async Task<NpgsqlConnection> OpenAsync(string connectionString, Guid? patientId = null, string? keycloakUserId = null, bool system = false)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.patient_id', @id, false), set_config('app.establishment_id', '', false), set_config('app.keycloak_user_id', @sub, false), set_config('app.patient_system', @system, false)";
        command.Parameters.AddWithValue("id", patientId?.ToString() ?? string.Empty);
        command.Parameters.AddWithValue("sub", keycloakUserId ?? string.Empty);
        command.Parameters.AddWithValue("system", system ? "on" : string.Empty);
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
