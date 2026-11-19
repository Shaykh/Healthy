using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests;

/// <summary>
/// Tests de fumée du harnais : prouvent que les conteneurs démarrent et que le code de production
/// (publisher, outbox, consumer host) peut être piloté contre un vrai PostgreSQL et un vrai RabbitMQ.
/// Chaque test utilise des noms RabbitMQ uniques (décision D7) et ne touche jamais <c>healthy.exchange</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SmokeTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Given_Containers_When_PublishingThroughPublisher_Then_MessageIsReceived()
    {
        var names = MessagingTestNames.Create();
        // Le constructeur du publisher se connecte de façon synchrone : l'instancier après le démarrage de la fixture.
        using var publisher = new RabbitMQMessagePublisher(
            names.ToConfiguration(rabbit.ConnectionString),
            NullLogger<RabbitMQMessagePublisher>.Instance);
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey);

        var patientId = Guid.NewGuid();
        await publisher.PublishAsync(new PatientCreatedIntegrationEvent { PatientId = patientId, FirstName = "Ada" },
            names.Exchange, names.RoutingKey);

        var message = await client.GetMessageAsync(names.Queue, Timeout);

        message.ShouldNotBeNull();
        message.RoutingKey.ShouldBe(names.RoutingKey);
        message.Properties.MessageId.ShouldNotBeNullOrWhiteSpace();
        JsonSerializer.Deserialize<PatientCreatedIntegrationEvent>(message.Body)!.PatientId.ShouldBe(patientId);
    }

    [Fact]
    public async Task Given_TestDbContext_When_WritingOutboxMessage_Then_RowIsPersisted()
    {
        var connectionString = await postgres.CreateDatabaseAsync("outbox_smoke");
        var options = new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(connectionString).Options;

        await using (var context = new TestMessagingDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            var writer = new EfCoreOutboxWriter(context);
            await writer.EnqueueAsync("exchange", "routing.key", "SomeEvent", "{\"a\":1}");
            await context.SaveChangesAsync();
        }

        await using var verification = new TestMessagingDbContext(options);
        var row = await verification.OutboxMessages.SingleAsync();
        row.RoutingKey.ShouldBe("routing.key");
        row.PayloadJson.ShouldBe("{\"a\":1}");
        row.ProcessedAtUtc.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ConsumerHost_When_EventIsPublished_Then_HandlerIsCalledAndMessageIsRecordedAsProcessed()
    {
        var names = MessagingTestNames.Create();
        var connectionString = await postgres.CreateDatabaseAsync("consumer_smoke");
        var configuration = names.ToConfiguration(rabbit.ConnectionString, connectionString);
        var dbOptions = new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(connectionString).Options;
        await using (var setup = new TestMessagingDbContext(dbOptions))
            await setup.Database.EnsureCreatedAsync();

        var probe = new HandlerProbe();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddSingleton(probe);
        services.AddDbContext<TestMessagingDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<TestMessagingDbContext>());
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, RecordingHandler>();
        services.AddIntegrationEventConsumer(b => b
            .AddSubscription<PatientCreatedIntegrationEvent>(names.Queue, names.RoutingKey)
            .WithProcessedMessageStore<ProcessedMessageStoreEfCore>());

        await using var provider = services.BuildServiceProvider();
        var host = provider.GetServices<IHostedService>().OfType<RabbitMQIntegrationEventConsumerHost>().Single();
        await host.StartAsync(CancellationToken.None);
        try
        {
            var messageId = Guid.NewGuid().ToString();
            var patientId = Guid.NewGuid();
            await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
            await client.PublishRawAsync(names.Exchange, names.RoutingKey,
                JsonSerializer.Serialize(new PatientCreatedIntegrationEvent { PatientId = patientId }), messageId);

            var received = await probe.Received.Task.WaitAsync(Timeout);
            received.PatientId.ShouldBe(patientId);

            // Laisse le consommateur acquitter, puis l'arrête : un message non acquitté retournerait dans la file.
            await Task.Delay(500);
            await host.StopAsync(CancellationToken.None);

            await using var verification = new TestMessagingDbContext(dbOptions);
            (await verification.ProcessedIntegrationMessages.AnyAsync(p => p.MessageId == messageId)).ShouldBeTrue();
            (await client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>Signale au test que le gestionnaire a reçu l'événement.</summary>
    private sealed class HandlerProbe
    {
        public TaskCompletionSource<PatientCreatedIntegrationEvent> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class RecordingHandler(HandlerProbe probe) : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
    {
        public Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
        {
            probe.Received.TrySetResult(integrationEvent);
            return Task.CompletedTask;
        }
    }
}
