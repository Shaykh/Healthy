using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.IntegrationTests.Outbox;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests;

/// <summary>
/// Tests de fumée du harnais : prouvent que les conteneurs démarrent et que le code de production
/// (producteur, outbox, hôte consommateur) peut être piloté contre un vrai PostgreSQL et un vrai RabbitMQ.
/// Chaque test utilise des noms RabbitMQ uniques (décision D7), ne touche jamais <c>healthy.exchange</c>
/// et supprime en fin de scénario les files et exchanges qu'il a créés.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SmokeTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    /// <summary>Exchange lu par <c>EfCoreOutboxWriter</c> (D8).</summary>
    private static readonly IConfiguration OutboxConfiguration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMQ:ExchangeName"] = "smoke.test" })
        .Build();

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public Task Given_Containers_When_PublishingThroughPublisher_Then_MessageIsReceived() => RunPublicationScenarioAsync();

    [Fact]
    public async Task Given_TestDbContext_When_WritingOutboxMessage_Then_RowIsPersisted()
    {
        var connectionString = await postgres.CreateDatabaseAsync("outbox_smoke");
        var options = new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(connectionString).Options;

        await using (var context = new TestMessagingDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            var writer = OutboxWriterTestSupport.CreateWriter(context, OutboxConfiguration);
            await writer.EnqueueAsync("routing.key", "SomeEvent", "{\"a\":1}");
            await context.SaveChangesAsync();
        }

        await using var verification = new TestMessagingDbContext(options);
        var row = await verification.OutboxMessages.SingleAsync();
        row.Exchange.ShouldBe("smoke.test");
        row.RoutingKey.ShouldBe("routing.key");
        row.PayloadJson.ShouldBe("{\"a\":1}");
        row.ProcessedAtUtc.ShouldBeNull();
    }

    /// <summary>
    /// Le payload est ici publié en PascalCase (options par défaut), <b>volontairement</b> : c'est le seul format que l'hôte consommateur
    /// sait lire tant que le défaut 1.8 (REV-00-001) n'est pas corrigé. Voir le test
    /// <see cref="Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent"/> pour le format de production (test rouge du défaut 1.8).
    /// </summary>
    [Fact]
    public Task Given_ConsumerHost_When_EventIsPublished_Then_HandlerIsCalledAndMessageIsRecordedAsProcessed() =>
        RunConsumptionScenarioAsync(PascalCasePayload);

    /// <summary>
    /// Rejoue deux fois, dans la même collection et sur les mêmes conteneurs (sans les redémarrer), les scénarios de
    /// publication et de consommation : prouve l'isolation par noms uniques (D7) et le nettoyage des ressources.
    /// Le scénario de consommation utilise le payload PascalCase (voir REV-00-001).
    /// </summary>
    [Fact]
    public async Task Given_SameContainers_When_ScenariosAreRunTwice_Then_BothRunsPassIndependently()
    {
        for (var run = 1; run <= 2; run++)
        {
            await RunPublicationScenarioAsync();
            await RunConsumptionScenarioAsync(PascalCasePayload);
        }
    }

    /// <summary>
    /// Consommation d'un payload au <b>format producteur</b> (camelCase, comme l'écrit l'outbox en production).
    /// Test **rouge** du défaut 1.8 (REV-00-001), activé au démarrage de l'itération 01 : l'hôte consommateur désérialise avec les options
    /// par défaut, sensibles à la casse, et le handler reçoit donc un <c>PatientId</c> vide. Il passe au vert avec
    /// <c>IntegrationEventJson.Options</c> (Task 6, décision D9).
    /// </summary>
    [Fact]
    public Task Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent() =>
        RunConsumptionScenarioAsync(IntegrationEventPayload.Serialize);

    /// <summary>Publication via <c>PublishJsonAsync</c>, le chemin réellement emprunté par l'outbox, avec un payload au format producteur.</summary>
    private async Task RunPublicationScenarioAsync()
    {
        var names = MessagingTestNames.Create();
        // Le publisher se connecte paresseusement, à la première publication.
        await using var publisher = new RabbitMQMessagePublisher(
            names.ToConfiguration(rabbit.ConnectionString),
            NullLogger<RabbitMQMessagePublisher>.Instance);
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        try
        {
            await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey);

            var patientId = Guid.NewGuid();
            var payload = IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = patientId, FirstName = "Ada" });
            await publisher.PublishJsonAsync(payload, names.Exchange, names.RoutingKey);

            var message = await client.GetMessageAsync(names.Queue, Timeout);

            message.ShouldNotBeNull();
            message.RoutingKey.ShouldBe(names.RoutingKey);
            message.Properties.MessageId.ShouldNotBeNullOrWhiteSpace();
            // Le corps est relu au format producteur (camelCase) : il est republié tel quel par l'outbox.
            using var document = JsonDocument.Parse(message.Body);
            document.RootElement.GetProperty("patientId").GetGuid().ShouldBe(patientId);
        }
        finally
        {
            // Nettoyage non masquant (REV-00-016) : une erreur AMQP du scénario ne doit pas être remplacée par celle du nettoyage.
            await client.CleanupAsync(names.Exchange, names.Queue);
        }
    }

    /// <summary>Sérialisation avec les options par défaut (PascalCase) : seul format que l'hôte consommateur sait lire aujourd'hui.</summary>
    private static string PascalCasePayload(PatientCreatedIntegrationEvent integrationEvent) => JsonSerializer.Serialize(integrationEvent);

    /// <summary>
    /// Consommation par <c>RabbitMQIntegrationEventConsumerHost</c> avec idempotence persistée.
    /// <paramref name="serialize"/> choisit le format du payload : les tests actifs publient en PascalCase, volontairement, tant que le
    /// défaut 1.8 (REV-00-001) n'est pas corrigé ; le test du défaut 1.8 utilise le format producteur (camelCase).
    /// </summary>
    private async Task RunConsumptionScenarioAsync(Func<PatientCreatedIntegrationEvent, string> serialize)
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
            var patientId = Guid.NewGuid();
            await client.PublishRawAsync(names.Exchange, names.RoutingKey,
                serialize(new PatientCreatedIntegrationEvent { PatientId = patientId }), messageId);

            var received = await probe.Received.Task.WaitAsync(Timeout);
            received.PatientId.ShouldBe(patientId);

            // Le consommateur écrit la ligne ProcessedIntegrationMessages (TryClaim) AVANT d'appeler le gestionnaire, puis acquitte
            // (BasicAck) après lui : ni le signal du gestionnaire ni cette ligne ne prouvent l'acquittement. Le seul signal fiable est
            // côté courtier : au moins un acquittement enregistré, plus aucun message prêt ni non acquitté. On attend ce signal
            // avant d'arrêter l'hôte, car un message non acquitté retournerait dans la file à la fermeture du canal.
            await management.WaitForAcknowledgementAsync(names.Queue, Timeout);
            await StopOnceAsync();

            // La ligne d'idempotence existe (posée par le claim) : critère de la Task 6, step 3b.
            await using var verification = new TestMessagingDbContext(dbOptions);
            (await verification.ProcessedIntegrationMessages.AnyAsync(p => p.MessageId == messageId)).ShouldBeTrue();

            (await client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
        }
        finally
        {
            await StopOnceAsync();
            // Nettoyage non masquant (REV-00-016), DLQ comprise.
            await client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue);
        }
    }

    /// <summary>Signale au test que le handler a reçu l'événement.</summary>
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
