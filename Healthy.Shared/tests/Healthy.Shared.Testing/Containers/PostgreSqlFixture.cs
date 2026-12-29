using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture xUnit qui démarre un conteneur PostgreSQL partagé par toute une collection de tests.
/// L'image est identique à celle du <c>docker-compose.yml</c> (parité développement / test) : PostgreSQL 19 avec PostGIS (itération 12, D17),
/// qui rétablit la parité rompue depuis la montée du compose en version 19 (REV-08-009).
/// </summary>
public class PostgreSqlFixture : IAsyncLifetime
{
    /// <summary>Image épinglée par digest, identique au docker-compose.yml du dépôt (image officielle <c>postgis/postgis</c>, PostgreSQL 19, PostGIS 3.7).</summary>
    public const string Image = "postgis/postgis:19-3.7-alpine@sha256:e26b52b9482e07093cd79d8d302f5615bf452fd9d8584e2673762fd3394a1db4";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).WithCommand("-c", "max_connections=400").Build();

    /// <summary>Chaîne de connexion vers la base par défaut du conteneur (disponible après le démarrage).</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Nom du rôle propriétaire des bases et des tables (migrations), identique à celui de <c>docker/postgres/init.sql</c>.</summary>
    public const string MigratorRole = "healthy_migrator";

    /// <summary>Nom du rôle des services (ni superutilisateur ni <c>BYPASSRLS</c>), identique à celui de <c>docker/postgres/init.sql</c>.</summary>
    public const string AppRole = "healthy_app";

    /// <summary>Rôle système d'Appointment (itération 15, D5), identique à celui de <c>docker/postgres/init.sql</c> : ni superutilisateur ni <c>BYPASSRLS</c>, lecture seule d'une vue.</summary>
    public const string AppointmentSystemRole = "healthy_appointment_system";

    /// <summary>Rôle système de Payment (itération 17, D15) : ni superutilisateur ni <c>BYPASSRLS</c>, lecture seule des vues de supervision.</summary>
    public const string PaymentSystemRole = "healthy_payment_system";

    // Mots de passe réservés aux conteneurs de test éphémères ; ils ne servent nulle part ailleurs.
    private const string MigratorPassword = "healthy_migrator_test";
    private const string AppPassword = "healthy_app_test";
    private const string AppointmentSystemPassword = "healthy_appointment_system_test";
    private const string PaymentSystemPassword = "healthy_payment_system_test";

    /// <summary>
    /// Chaîne de connexion du rôle applicatif <c>healthy_app</c> vers la base par défaut du conteneur.
    /// Pour une base créée par <see cref="CreateDatabaseAsync"/>, utiliser <see cref="ToAppConnectionString"/>.
    /// </summary>
    public string AppConnectionString => ToAppConnectionString(ConnectionString);

    /// <summary>
    /// Chaîne de connexion du rôle <c>healthy_migrator</c> (propriétaire des objets) vers la base par défaut du conteneur.
    /// Pour une base créée par <see cref="CreateDatabaseAsync"/>, utiliser <see cref="ToMigratorConnectionString"/>.
    /// </summary>
    public string MigratorConnectionString => ToMigratorConnectionString(ConnectionString);

    /// <summary>Transpose une chaîne de connexion (même base) sous le rôle applicatif <c>healthy_app</c>.</summary>
    /// <param name="connectionString">Chaîne de connexion d'une base du conteneur.</param>
    public static string ToAppConnectionString(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = AppRole, Password = AppPassword }.ConnectionString;

    /// <summary>Transpose une chaîne de connexion (même base) sous le rôle <c>healthy_migrator</c>.</summary>
    /// <param name="connectionString">Chaîne de connexion d'une base du conteneur.</param>
    public static string ToMigratorConnectionString(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = MigratorRole, Password = MigratorPassword }.ConnectionString;

    /// <summary>Transpose une chaîne de connexion (même base) sous le rôle système d'Appointment.</summary>
    /// <param name="connectionString">Chaîne de connexion d'une base du conteneur.</param>
    public static string ToAppointmentSystemConnectionString(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = AppointmentSystemRole, Password = AppointmentSystemPassword }.ConnectionString;

    /// <summary>Transpose une chaîne de connexion (même base) sous le rôle système de Payment.</summary>
    /// <param name="connectionString">Chaîne de connexion d'une base du conteneur.</param>
    public static string ToPaymentSystemConnectionString(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = PaymentSystemRole, Password = PaymentSystemPassword }.ConnectionString;

    /// <summary>
    /// Démarre le conteneur puis crée les rôles de la plateforme (D2 de l'itération 09), sur le modèle de <c>docker/postgres/init.sql</c>.
    /// </summary>
    public virtual async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var admin = new NpgsqlConnection(ConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText =
            $"CREATE ROLE {MigratorRole} LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD '{MigratorPassword}'; " +
            $"CREATE ROLE {AppRole} LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD '{AppPassword}'; " +
            $"CREATE ROLE {AppointmentSystemRole} LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD '{AppointmentSystemPassword}'; " +
            $"CREATE ROLE {PaymentSystemRole} LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD '{PaymentSystemPassword}';";
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Crée une base neuve pour Appointment (voir <see cref="CreateDatabaseAsync"/>), y installe <c>btree_gist</c> et accorde au rôle système d'Appointment
    /// la connexion et l'usage du schéma, comme <c>docker/postgres/init-appointment.sql</c> ; ses droits sur la vue viennent de la migration.
    /// </summary>
    /// <param name="name">Préfixe lisible du nom de base.</param>
    /// <returns>Chaîne de connexion du superutilisateur du conteneur vers la nouvelle base.</returns>
    public async Task<string> CreateAppointmentDatabaseAsync(string name)
    {
        var connectionString = await CreateDatabaseAsync(name);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "CREATE EXTENSION IF NOT EXISTS btree_gist; " +
            $"GRANT CONNECT ON DATABASE \"{connection.Database}\" TO {AppointmentSystemRole}; GRANT USAGE ON SCHEMA public TO {AppointmentSystemRole};";
        await command.ExecuteNonQueryAsync();
        return connectionString;
    }

    /// <summary>
    /// Crée une base neuve pour Payment et accorde au rôle système de Payment la connexion et l'usage du schéma ; ses droits sur les vues viennent de la migration.
    /// </summary>
    /// <param name="name">Préfixe lisible du nom de base.</param>
    /// <returns>Chaîne de connexion du superutilisateur du conteneur vers la nouvelle base.</returns>
    public async Task<string> CreatePaymentDatabaseAsync(string name)
    {
        var connectionString = await CreateDatabaseAsync(name);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"GRANT CONNECT ON DATABASE \"{connection.Database}\" TO {PaymentSystemRole}; GRANT USAGE ON SCHEMA public TO {PaymentSystemRole};";
        await command.ExecuteNonQueryAsync();
        return connectionString;
    }

    /// <inheritdoc />
    public virtual async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary>
    /// Crée une base neuve et renvoie sa chaîne de connexion, ce qui isole les classes de test entre elles.
    /// Un suffixe aléatoire est ajouté au nom pour éviter toute collision.
    /// La base est créée comme celles de <c>docker/postgres/init-database.sql</c> : propriétaire <c>healthy_migrator</c>,
    /// droits de <c>healthy_app</c> par privilèges par défaut. La chaîne renvoyée reste celle du superutilisateur du conteneur
    /// (les tests existants n'en dépendent pas autrement) ; <see cref="ToAppConnectionString"/> et <see cref="ToMigratorConnectionString"/>
    /// donnent les chaînes des deux rôles pour la même base.
    /// </summary>
    /// <param name="name">Préfixe lisible du nom de base (nettoyé et tronqué pour PostgreSQL).</param>
    /// <remarks>
    /// Les bases créées ne sont jamais supprimées : le nettoyage repose sur la durée de vie du conteneur (éphémère, détruit par Ryuk).
    /// Si la réutilisation des conteneurs Testcontainers est activée un jour, ajouter une suppression explicite.
    /// </remarks>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        var safe = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9_]", "_");
        if (safe.Length > 30)
            safe = safe[..30];
        var databaseName = $"{safe}_{Guid.NewGuid():N}";

        await using (var admin = new NpgsqlConnection(ConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText =
                $"CREATE DATABASE \"{databaseName}\" OWNER {MigratorRole}; " +
                $"GRANT CONNECT ON DATABASE \"{databaseName}\" TO {AppRole};";
            await command.ExecuteNonQueryAsync();
        }

        var databaseConnectionString = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = databaseName }.ConnectionString;

        await using (var admin = new NpgsqlConnection(databaseConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText =
                $"ALTER SCHEMA public OWNER TO {MigratorRole}; " +
                $"GRANT USAGE ON SCHEMA public TO {AppRole}; " +
                $"ALTER DEFAULT PRIVILEGES FOR ROLE {MigratorRole} IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {AppRole}; " +
                $"ALTER DEFAULT PRIVILEGES FOR ROLE {MigratorRole} IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO {AppRole};";
            await command.ExecuteNonQueryAsync();
        }

        return databaseConnectionString;
    }

    /// <summary>
    /// Applique les migrations EF Core réelles d'un <typeparamref name="TContext"/> sur la base indiquée (Npgsql).
    /// Ce helper n'est pas appelé par les tests de <c>Healthy.Shared</c> (le DbContext de test n'a pas de migrations) ;
    /// il sera utilisé par l'itération 03 avec les DbContext des services.
    /// </summary>
    /// <typeparam name="TContext">Type du DbContext à migrer.</typeparam>
    /// <param name="connectionString">Chaîne de connexion de la base cible (voir <see cref="CreateDatabaseAsync"/>).</param>
    /// <param name="factory">Construit le contexte à partir des options Npgsql préparées.</param>
    /// <param name="configureNpgsql">Configuration facultative du fournisseur (par exemple <c>UseNetTopologySuite()</c> pour un modèle géographique).</param>
    public static async Task MigrateAsync<TContext>(
        string connectionString,
        Func<DbContextOptions<TContext>, TContext> factory,
        Action<Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder>? configureNpgsql = null)
        where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<TContext>().UseNpgsql(connectionString, configureNpgsql).Options;
        await using var context = factory(options);
        await context.Database.MigrateAsync();
    }
}
