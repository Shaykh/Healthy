using Microsoft.Extensions.DependencyInjection;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;

namespace Healthy.Notification.IntegrationTests.Infrastructure;

/// <summary>
/// Fabrique de l'API Notification pour les tests d'API (itération 03, tâche 6) : base PostgreSQL migrée, authentification de test, <b>sans courtier</b>
/// (<c>rabbitConnectionString</c> vide) : l'outbox, le consommateur et la purge sont retirés de l'hôte.
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test.</param>
public sealed class NotificationNoBrokerApiFactory(string postgresConnectionString)
    : ApiFactoryBase<Program, NotificationDbContext>(postgresConnectionString, string.Empty, string.Empty);

/// <summary>
/// Hôte de test jetable : base neuve, API démarrée et client HTTP authentifié par les rôles demandés (anonyme si aucun rôle).
/// </summary>
public sealed class NotificationApiHost : IAsyncDisposable
{
    private readonly NotificationNoBrokerApiFactory _factory;

    private NotificationApiHost(NotificationNoBrokerApiFactory factory, HttpClient client)
    {
        _factory = factory;
        Client = client;
    }

    /// <summary>Client HTTP de l'API (en-tête <c>X-Test-Roles</c> renseigné si des rôles ont été fournis).</summary>
    public HttpClient Client { get; }

    /// <summary>Crée une base neuve, démarre l'API et renvoie un client authentifié avec <paramref name="roles"/> (anonyme si vide).</summary>
    /// <param name="postgres">Fixture PostgreSQL de la collection.</param>
    /// <param name="roles">Rôles de l'utilisateur de test ; aucun = requêtes anonymes.</param>
    public static async Task<NotificationApiHost> StartAsync(PostgreSqlFixture postgres, params string[] roles)
    {
        var connectionString = await postgres.CreateDatabaseAsync("notification_api_it");
        var factory = new NotificationNoBrokerApiFactory(connectionString);
        var client = factory.CreateClient();
        if (roles.Length > 0)
            client.WithRoles(roles);
        return new NotificationApiHost(factory, client);
    }

    /// <summary>
    /// Insère des notifications directement par le <c>DbContext</c> (l'API n'expose ni création ni suppression ; décision D8).
    /// </summary>
    /// <param name="notifications">Notifications à enregistrer.</param>
    public async Task SeedAsync(params NotificationEntity[] notifications)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
