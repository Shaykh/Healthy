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

namespace Healthy.Shared.Infrastructure.IntegrationTests.Messaging;

/// <summary>
/// Itération 06, Task 3 (7.7, D18) : à la fermeture du canal d'un consommateur, l'hôte recrée le canal et le consommateur dans le
/// processus (attente croissante bornée), sans arrêter l'application. Un message publié après la fermeture est consommé.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ConsumerChannelRecoveryTests(RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Fermeture forcée du canal du consommateur (hôte non arrêté) : sans reprise, le consommateur reste arrêté sur l'instance
    /// et le second message n'est jamais consommé.
    /// </summary>
    [Fact]
    public async Task Given_ConsumerChannelForciblyClosed_When_MessagePublishedAfterwards_Then_ItIsConsumed()
    {
        var names = MessagingTestNames.Create();
        var handled = new HandledMessages();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(names.ToConfiguration(rabbit.ConnectionString));
        services.AddSingleton(handled);
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, RecordingHandler>();
        services.AddIntegrationEventConsumer(b => b
            .AddSubscription<PatientCreatedIntegrationEvent>(names.Queue, names.RoutingKey)
            .WithProcessedMessageStore<ProcessedMessageStoreInMemory>());
        await using var provider = services.BuildServiceProvider();
        var host = provider.GetServices<IHostedService>().OfType<RabbitMQIntegrationEventConsumerHost>().Single();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);

        await host.StartAsync(CancellationToken.None);
        try
        {
            var first = Guid.NewGuid();
            await client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = first }), Guid.NewGuid().ToString());
            await Eventually.AssertAsync(() => Task.FromResult(handled.Contains(first)), Timeout);

            var closedChannel = host.ConsumerChannels.Single();
            await closedChannel.CloseAsync(320, "closed by the test", abort: false);
            closedChannel.IsClosed.ShouldBeTrue();

            var second = Guid.NewGuid();
            await client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = second }), Guid.NewGuid().ToString());

            await Eventually.AssertAsync(() => Task.FromResult(handled.Contains(second)), Timeout);
            host.ConsumerChannels.Single().ShouldNotBeSameAs(closedChannel, "the host must have recreated the channel");
            host.ConsumerChannels.Single().IsOpen.ShouldBeTrue();
            (await client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
            await client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue);
        }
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
