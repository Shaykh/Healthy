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

    private readonly RabbitMqContainer _container = new RabbitMqBuilder(Image).Build();

    /// <summary>Chaîne de connexion au format <c>amqp://</c> (disponible après le démarrage).</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <inheritdoc />
    public Task InitializeAsync() => _container.StartAsync();

    /// <inheritdoc />
    public async Task DisposeAsync() => await _container.DisposeAsync();
}
