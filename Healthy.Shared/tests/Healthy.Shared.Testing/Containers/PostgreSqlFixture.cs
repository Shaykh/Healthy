using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture xUnit qui démarre un conteneur PostgreSQL partagé par toute une collection de tests.
/// L'image est identique à celle du <c>docker-compose.yml</c> (parité développement / test).
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    /// <summary>Image épinglée, identique au docker-compose.yml du dépôt.</summary>
    public const string Image = "postgres:16-alpine";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).Build();

    /// <summary>Chaîne de connexion vers la base par défaut du conteneur (disponible après le démarrage).</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <inheritdoc />
    public Task InitializeAsync() => _container.StartAsync();

    /// <inheritdoc />
    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary>
    /// Crée une base neuve et renvoie sa chaîne de connexion, ce qui isole les classes de test entre elles.
    /// Un suffixe aléatoire est ajouté au nom pour éviter toute collision.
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
            command.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = databaseName }.ConnectionString;
    }

    /// <summary>
    /// Applique les migrations EF Core réelles d'un <typeparamref name="TContext"/> sur la base indiquée (Npgsql).
    /// Ce helper n'est pas appelé par les tests de <c>Healthy.Shared</c> (le DbContext de test n'a pas de migrations) ;
    /// il sera utilisé par l'itération 03 avec les DbContext des services.
    /// </summary>
    /// <typeparam name="TContext">Type du DbContext à migrer.</typeparam>
    /// <param name="connectionString">Chaîne de connexion de la base cible (voir <see cref="CreateDatabaseAsync"/>).</param>
    /// <param name="factory">Construit le contexte à partir des options Npgsql préparées.</param>
    public static async Task MigrateAsync<TContext>(string connectionString, Func<DbContextOptions<TContext>, TContext> factory)
        where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<TContext>().UseNpgsql(connectionString).Options;
        await using var context = factory(options);
        await context.Database.MigrateAsync();
    }
}
