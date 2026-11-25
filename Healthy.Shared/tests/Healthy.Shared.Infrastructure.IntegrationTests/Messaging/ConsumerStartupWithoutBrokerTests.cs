using System.Net;
using System.Net.Sockets;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Testcontainers.RabbitMq;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Messaging;

/// <summary>
/// Itération 06, Task 3, Step 5 (D23) : l'hôte consommateur démarre alors que le courtier est indisponible, puis établit la connexion
/// et les abonnements en arrière-plan quand le courtier apparaît ; un message publié ensuite est consommé.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ConsumerStartupWithoutBrokerTests
{
    // Les tentatives en arrière-plan ont lieu à 1, 3, 7, 15, 31 s... : la marge couvre le démarrage du conteneur et l'attente bornée.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    /// <summary>
    /// Port local réservé (puis libéré) : l'hôte démarre contre ce port fermé, puis un conteneur RabbitMQ dédié est publié sur ce même port.
    /// Le conteneur partagé de la collection n'est pas arrêté (il sert aux autres tests). Fragilité résiduelle : un autre processus
    /// pourrait prendre le port entre sa libération et le démarrage du conteneur (fenêtre de quelques secondes, peu probable).
    /// </summary>
    [Fact]
    public async Task Given_BrokerUnavailableAtStartup_When_BrokerStartsLaterAndMessagePublished_Then_HostConnectsAndConsumesIt()
    {
        var names = MessagingTestNames.Create();
        var port = ReserveFreePort();
        // Identifiants explicites, identiques à ceux du conteneur dédié (l'utilisateur guest est refusé hors loopback).
        const string user = "healthy-it";
        const string password = "healthy-it";
        var connectionString = $"amqp://{user}:{password}@127.0.0.1:{port}";
        var handled = new HandledMessages();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(names.ToConfiguration(connectionString));
        services.AddSingleton(handled);
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, RecordingHandler>();
        services.AddIntegrationEventConsumer(b => b
            .AddSubscription<PatientCreatedIntegrationEvent>(names.Queue, names.RoutingKey)
            .WithProcessedMessageStore<ProcessedMessageStoreInMemory>());
        await using var provider = services.BuildServiceProvider();
        var host = provider.GetServices<IHostedService>().OfType<RabbitMQIntegrationEventConsumerHost>().Single();

        // Le courtier est injoignable : le démarrage ne lève pas et ne bloque pas.
        await host.StartAsync(CancellationToken.None);
        try
        {
            host.ConsumerChannels.ShouldBeEmpty();

            await using var container = new RabbitMqBuilder(RabbitMqFixture.Image)
                .WithUsername(user)
                .WithPassword(password)
                .WithPortBinding(port, 5672)
                .Build();
            await container.StartAsync();

            // Connexion et abonnement établis en arrière-plan (la file existe quand le canal du consommateur est créé).
            await Eventually.AssertAsync(() => Task.FromResult(host.ConsumerChannels.Count == 1), Timeout);

            await using var client = await RabbitMqTestClient.ConnectAsync(connectionString);
            var id = Guid.NewGuid();
            await client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = id }), Guid.NewGuid().ToString());

            await Eventually.AssertAsync(() => Task.FromResult(handled.Contains(id)), Timeout);
            (await client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    private static int ReserveFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private sealed class HandledMessages
    {
        private readonly List<Guid> _ids = [];

        public void Add(Guid id)
        {
            lock (_ids)
                _ids.Add(id);
        }

        public bool Contains(Guid id)
        {
            lock (_ids)
                return _ids.Contains(id);
        }
    }

    private sealed class RecordingHandler(HandledMessages handled) : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
    {
        public Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
        {
            handled.Add(integrationEvent.PatientId);
            return Task.CompletedTask;
        }
    }
}
