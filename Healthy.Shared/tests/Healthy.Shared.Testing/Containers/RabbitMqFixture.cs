using Testcontainers.RabbitMq;
using Xunit;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture xUnit qui démarre un conteneur RabbitMQ partagé par toute une collection de tests.
/// Le courtier étant partagé, chaque test doit utiliser ses propres noms (voir <see cref="Messaging.MessagingTestNames"/>).
/// </summary>
public sealed class RabbitMqFixture : IAsyncLifetime
{
    /// <summary>Image épinglée, identique à celle du docker-compose.yml du dépôt.</summary>
    public const string Image = "rabbitmq:3-management-alpine";

    /// <summary>Port de l'API HTTP de management (plugin présent dans l'image <c>-management</c>).</summary>
    private const int ManagementPort = 15672;

    // Intervalle d'échantillonnage des statistiques de management ramené de 5 s (défaut) à 100 ms : les compteurs
    // lus par RabbitMqManagementClient (acquittements, messages non acquittés) sont rafraîchis presque immédiatement.
    private readonly RabbitMqContainer _container = new RabbitMqBuilder(Image)
        .WithPortBinding(ManagementPort, true)
        .WithEnvironment("RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS", "-rabbit collect_statistics_interval 100")
        .Build();

    /// <summary>Chaîne de connexion au format <c>amqp://</c> (disponible après le démarrage).</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <summary>
    /// Adresse de l'API de management (<c>http://hôte:port</c>), disponible après le démarrage.
    /// Les identifiants sont ceux de <see cref="ConnectionString"/>.
    /// </summary>
    public Uri ManagementUri => new($"http://{_container.Hostname}:{_container.GetMappedPublicPort(ManagementPort)}");

    /// <inheritdoc />
    public Task InitializeAsync() => _container.StartAsync();

    /// <inheritdoc />
    public async Task DisposeAsync() => await _container.DisposeAsync();
}
