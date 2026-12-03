using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace Healthy.Shared.Testing.Containers;

/// <summary>
/// Fixture xUnit qui démarre un conteneur Redis partagé par toute une collection de tests (conteneur générique de Testcontainers,
/// aucun package supplémentaire). Chaque test utilise ses propres clés.
/// </summary>
public sealed class RedisFixture : IAsyncLifetime
{
    /// <summary>Image épinglée, identique à celle du docker-compose.yml du dépôt.</summary>
    public const string Image = "redis:7-alpine@sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe";

    private const int RedisPort = 6379;

    private readonly IContainer _container = new ContainerBuilder(Image)
        .WithPortBinding(RedisPort, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("redis-cli", "ping"))
        .Build();

    /// <summary>Chaîne de connexion StackExchange.Redis (<c>hôte:port</c>), disponible après le démarrage.</summary>
    public string ConnectionString => $"{_container.Hostname}:{_container.GetMappedPublicPort(RedisPort)}";

    /// <inheritdoc />
    public Task InitializeAsync() => _container.StartAsync();

    /// <inheritdoc />
    public async Task DisposeAsync() => await _container.DisposeAsync();
}
