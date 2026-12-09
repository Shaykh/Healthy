using Npgsql;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture PostgreSQL + PostGIS (itération 12, D17) : même conteneur que <see cref="PostgreSqlFixture"/> (image PostGIS 19), avec en plus la création
/// de bases où les extensions de Directory (<c>postgis</c>, <c>unaccent</c>, <c>pg_trgm</c>) sont installées. Les extensions sont créées par le
/// superutilisateur du conteneur, comme le fait <c>docker/postgres/init-database.sql</c> pour la base <c>HealthyDirectory</c>.
/// </summary>
public sealed class PostGisFixture : PostgreSqlFixture
{
    /// <summary>Rôle système de Directory (D3), identique à celui de <c>docker/postgres/init.sql</c> : ni superutilisateur ni <c>BYPASSRLS</c>.</summary>
    public const string DirectorySystemRole = "healthy_directory_system";

    // Mot de passe réservé aux conteneurs de test éphémères.
    private const string DirectorySystemPassword = "healthy_directory_system_test";

    /// <summary>Transpose une chaîne de connexion (même base) sous le rôle système de Directory.</summary>
    /// <param name="connectionString">Chaîne de connexion d'une base du conteneur.</param>
    public static string ToDirectorySystemConnectionString(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = DirectorySystemRole, Password = DirectorySystemPassword }.ConnectionString;

    /// <summary>Démarre le conteneur, crée les rôles communs (voir <see cref="PostgreSqlFixture.InitializeAsync"/>) puis le rôle système de Directory.</summary>
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        await using var admin = new NpgsqlConnection(ConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText =
            $"CREATE ROLE {DirectorySystemRole} LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD '{DirectorySystemPassword}';";
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Extensions installées dans une base créée par <see cref="CreateGeoDatabaseAsync"/>.</summary>
    public static readonly IReadOnlyList<string> Extensions = ["postgis", "unaccent", "pg_trgm"];

    /// <summary>
    /// Crée une base neuve (voir <see cref="PostgreSqlFixture.CreateDatabaseAsync"/>) puis y installe <see cref="Extensions"/>.
    /// </summary>
    /// <param name="name">Préfixe lisible du nom de base.</param>
    /// <returns>Chaîne de connexion du superutilisateur du conteneur vers la nouvelle base.</returns>
    public async Task<string> CreateGeoDatabaseAsync(string name)
    {
        var connectionString = await CreateDatabaseAsync(name);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        foreach (var extension in Extensions)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE EXTENSION IF NOT EXISTS {extension}";
            await command.ExecuteNonQueryAsync();
        }

        await using (var grant = connection.CreateCommand())
        {
            // Comme docker/postgres/init-directory.sql : le rôle système se connecte et voit le schéma ; ses droits sur les tables viennent de la migration.
            grant.CommandText = $"GRANT CONNECT ON DATABASE \"{connection.Database}\" TO {DirectorySystemRole}; GRANT USAGE ON SCHEMA public TO {DirectorySystemRole};";
            await grant.ExecuteNonQueryAsync();
        }

        return connectionString;
    }
}
