using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Messaging;

/// <summary>
/// CT-09-008 (D7) : un événement écrit par l'outbox typée (vrai PostgreSQL) porte l'enveloppe v2, un consommateur existant
/// (vrai RabbitMQ, hôte consommateur de production) le lit sans changement, et un doublon reçu est traité comme un succès
/// (acquitté, gestionnaire appelé une seule fois, rien en file de rebut). Noms RabbitMQ uniques, jamais <c>healthy.exchange</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class EventEnvelopeV2Tests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly Guid Establishment = Guid.NewGuid();

    [Fact]
    public async Task Given_TypedOutboxEvent_When_ConsumedTwiceWithTheSameMessageId_Then_EnvelopeIsReadAndDuplicateIsASuccess()
    {
        var names = MessagingTestNames.Create();
        var connectionString = await postgres.CreateDatabaseAsync("envelope_v2");
        var configuration = names.ToConfiguration(rabbit.ConnectionString, connectionString);
        var producerConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Messaging:Producer"] = "Patient", ["RabbitMQ:ExchangeName"] = names.Exchange })
            .Build();
        var dbOptions = new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(connectionString + ";Pooling=false").Options;
        await using (var setup = new TestMessagingDbContext(dbOptions))
            await setup.Database.EnsureCreatedAsync();

        // 1. Écriture par la méthode typée de l'outbox, dans une vraie base : l'enveloppe est complétée.
        var patientId = Guid.NewGuid();
        string payload;
        await using (var context = new TestMessagingDbContext(dbOptions))
        {
            var writer = new EfCoreOutboxWriter(context, producerConfiguration, new FixedCorrelation("corr-it"), new FixedEstablishment(Establishment));
            await writer.EnqueueAsync(names.RoutingKey, new PatientCreatedIntegrationEvent { PatientId = patientId, FirstName = "Ada" });
            await context.SaveChangesAsync();
        }

        await using (var verification = new TestMessagingDbContext(dbOptions))
            payload = (await verification.OutboxMessages.SingleAsync()).PayloadJson;
        using (var document = JsonDocument.Parse(payload))
        {
            var root = document.RootElement;
            root.GetProperty("eventVersion").GetInt32().ShouldBe(1);
            root.GetProperty("producer").GetString().ShouldBe("Patient");
            root.GetProperty("correlationId").GetString().ShouldBe("corr-it");
            root.GetProperty("establishmentId").GetGuid().ShouldBe(Establishment);
            root.GetProperty("dataClassification").GetString().ShouldBe("personal");
        }

        // 2. Consommation par l'hôte de production, message livré deux fois (même MessageId).
        var probe = new HandlerProbe();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddSingleton(probe);
        services.AddDbContext<TestMessagingDbContext>(o => o.UseNpgsql(connectionString + ";Pooling=false"));
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<TestMessagingDbContext>());
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, RecordingHandler>();
        services.AddIntegrationEventConsumer(b => b
            .AddSubscription<PatientCreatedIntegrationEvent>(names.Queue, names.RoutingKey)
            .WithProcessedMessageStore<ProcessedMessageStoreEfCore>());

        await using var provider = services.BuildServiceProvider();
        var host = provider.GetServices<IHostedService>().OfType<RabbitMQIntegrationEventConsumerHost>().Single();
        var stopped = false;
        async Task StopOnceAsync()
        {
            if (stopped)
                return;
            stopped = true;
            await host.StopAsync(CancellationToken.None);
        }

        await host.StartAsync(CancellationToken.None);
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        using var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        try
        {
            var messageId = Guid.NewGuid().ToString();
            await client.PublishRawAsync(names.Exchange, names.RoutingKey, payload, messageId);
            var received = await probe.Received.Task.WaitAsync(Timeout);

            received.PatientId.ShouldBe(patientId);
            received.EventVersion.ShouldBe(1);
            received.Producer.ShouldBe("Patient");
            received.CorrelationId.ShouldBe("corr-it");
            received.EstablishmentId.ShouldBe(Establishment);
            received.DataClassification.ShouldBe(DataClassification.Personal);

            await management.WaitForAcknowledgementAsync(names.Queue, Timeout);

            // Doublon : même MessageId, acquitté sans second traitement.
            await client.PublishRawAsync(names.Exchange, names.RoutingKey, payload, messageId);
            await management.WaitForAcknowledgementAsync(names.Queue, Timeout, expectedAcks: 2);
            await StopOnceAsync();

            probe.Calls.ShouldBe(1);
            (await client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
            (await client.GetQueueDepthAsync(names.DeadLetterQueue)).ShouldBe(0u);
        }
        finally
        {
            await StopOnceAsync();
            await client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue);
        }
    }

    private sealed class HandlerProbe
    {
        private int _calls;

        public TaskCompletionSource<PatientCreatedIntegrationEvent> Received { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Calls => Volatile.Read(ref _calls);

        public void Record(PatientCreatedIntegrationEvent integrationEvent)
        {
            Interlocked.Increment(ref _calls);
            Received.TrySetResult(integrationEvent);
        }
    }

    private sealed class RecordingHandler(HandlerProbe probe) : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
    {
        public Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
        {
            probe.Record(integrationEvent);
            return Task.CompletedTask;
        }
    }

    private sealed class FixedCorrelation(string id) : ICorrelationIdAccessor
    {
        public string? GetCorrelationId() => id;
    }

    private sealed class FixedEstablishment(Guid id) : IEstablishmentContext
    {
        public Guid? EstablishmentId => id;
        public Guid? PatientId => null;
    }
}
