using System.Diagnostics;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>
/// Itération 06, Task 3 (7.1) : le producteur ne se connecte plus dans son constructeur. Un courtier arrêté ne doit pas empêcher
/// l'instanciation (donc le démarrage de l'API) ; l'échec ne survient qu'à la première publication.
/// </summary>
public sealed class RabbitMQMessagePublisherLazyInitializationTests
{
    /// <summary>Port fermé de la boucle locale : la connexion est refusée immédiatement.</summary>
    private const string UnreachableBroker = "amqp://guest:guest@127.0.0.1:1/";

    private static IConfiguration CreateConfiguration() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:RabbitMQ"] = UnreachableBroker,
            ["RabbitMQ:ExchangeName"] = "test.exchange.lazy"
        })
        .Build();

    [Fact]
    public void Given_BrokerUnreachable_When_CreatingPublisher_Then_DoesNotThrowAndDoesNotBlock()
    {
        var stopwatch = Stopwatch.StartNew();

        RabbitMQMessagePublisher? publisher = null;
        Should.NotThrow(() => publisher = new RabbitMQMessagePublisher(CreateConfiguration(), NullLogger<RabbitMQMessagePublisher>.Instance));

        publisher.ShouldNotBeNull();
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2), "the constructor must not attempt a connection");
    }

    [Fact]
    public async Task Given_PublisherNeverConnected_When_DisposedAsynchronously_Then_Completes()
    {
        var publisher = new RabbitMQMessagePublisher(CreateConfiguration(), NullLogger<RabbitMQMessagePublisher>.Instance);

        await Should.NotThrowAsync(async () => await publisher.DisposeAsync());
        await Should.NotThrowAsync(async () => await publisher.DisposeAsync());
    }

    [Fact]
    public async Task Given_BrokerUnreachable_When_Publishing_Then_FailsAtPublicationNotAtCreation()
    {
        await using var publisher = new RabbitMQMessagePublisher(CreateConfiguration(), NullLogger<RabbitMQMessagePublisher>.Instance);

        await Should.ThrowAsync<Exception>(() => publisher.PublishJsonAsync("{}", "test.exchange.lazy", "test.key"));
    }
}
