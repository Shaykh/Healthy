using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Healthy.Staff.Infrastructure.Persistence;

namespace Healthy.Staff.IntegrationTests.Infrastructure;

/// <summary>
/// Fabrique de l'API Staff pour les tests d'API (itération 03, tâche 6) : base PostgreSQL migrée, authentification de test, <b>sans courtier</b>
/// (<c>rabbitConnectionString</c> vide) : l'outbox, le consommateur et la purge sont retirés de l'hôte.
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test.</param>
public sealed class StaffApiFactory(string postgresConnectionString)
    : ApiFactoryBase<Program, StaffDbContext>(postgresConnectionString, string.Empty, string.Empty);

/// <summary>
/// Hôte de test jetable : base neuve, API démarrée et client HTTP authentifié par les rôles demandés (anonyme si aucun rôle).
/// </summary>
public sealed class StaffApiHost : IAsyncDisposable
{
    private readonly StaffApiFactory _factory;

    private StaffApiHost(StaffApiFactory factory, HttpClient client)
    {
        _factory = factory;
        Client = client;
    }

    /// <summary>Client HTTP de l'API (en-tête <c>X-Test-Roles</c> renseigné si des rôles ont été fournis).</summary>
    public HttpClient Client { get; }

    /// <summary>Crée une base neuve, démarre l'API et renvoie un client authentifié avec <paramref name="roles"/> (anonyme si vide).</summary>
    /// <param name="postgres">Fixture PostgreSQL de la collection.</param>
    /// <param name="roles">Rôles de l'utilisateur de test ; aucun = requêtes anonymes.</param>
    public static async Task<StaffApiHost> StartAsync(PostgreSqlFixture postgres, params string[] roles)
    {
        var connectionString = await postgres.CreateDatabaseAsync("staff_api_it");
        var factory = new StaffApiFactory(connectionString);
        var client = factory.CreateClient();
        if (roles.Length > 0)
            client.WithRoles(roles);
        return new StaffApiHost(factory, client);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
