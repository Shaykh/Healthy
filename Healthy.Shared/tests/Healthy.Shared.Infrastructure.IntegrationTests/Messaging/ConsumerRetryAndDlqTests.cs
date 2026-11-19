using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Messaging;

/// <summary>
/// Tests du retry différé et de la DLQ rejouable (itération 01, défauts 1.3 à 1.5). Le gestionnaire est scripté : il échoue pour
/// un nombre d'appels donné, puis réussit. Les délais de retry sont courts pour ne pas dépendre des délais par défaut
/// (5 s, 30 s, 2 min) ; la file d'un palier est nommée d'après son délai en millisecondes (D4).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ConsumerRetryAndDlqTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Défaut 1.3 : un message arrivé en DLQ puis rejoué (même corps, même <c>MessageId</c>, sans en-tête de retry) doit être retraité.
    /// Aujourd'hui, le claim n'est pas libéré avant la DLQ : le rejeu est acquitté et ignoré.
    /// </summary>
    [Fact]
    public async Task Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: int.MaxValue);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(100));
        try
        {
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }),
                Guid.NewGuid().ToString());

            await Eventually.AssertAsync(async () => await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue) >= 1, Timeout);

            // Le problème est « résolu » : le gestionnaire réussit désormais. On rejoue le message depuis la DLQ (procédure du runbook).
            probe.FailuresBeforeSuccess = 0;
            var deadLettered = await scenario.Client.GetMessageAsync(names.DeadLetterQueue, TimeSpan.FromSeconds(5));
            deadLettered.ShouldNotBeNull();
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey, deadLettered.Body, deadLettered.Properties.MessageId);

            var succeeded = await Task.WhenAny(probe.Succeeded.Task, Task.Delay(TimeSpan.FromSeconds(10)));
            (succeeded == probe.Succeeded.Task).ShouldBeTrue(
                "the replayed message must be handled again; the claim is not released before the DLQ (defect 1.3)");
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// Défauts 1.4 et 1.5 : une défaillance passagère du gestionnaire (3 échecs puis un succès au 4<sup>e</sup> appel, D10) doit être
    /// absorbée par le budget de retry, avec un délai réel entre les tentatives, sans passer par la DLQ.
    /// Aujourd'hui : 3 échecs immédiats (requeue sans délai) puis DLQ.
    /// </summary>
    [Fact]
    public async Task Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: 3);
        await using var scenario = await ConsumerScenario.StartAsync(
            postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1));
        try
        {
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }),
                Guid.NewGuid().ToString());

            // Attend l'issue : succès du gestionnaire, ou arrivée du message en DLQ.
            await Eventually.AssertAsync(async () =>
                probe.Succeeded.Task.IsCompleted || await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue) >= 1, Timeout);

            (await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue)).ShouldBe(0u,
                "a transient failure within the retry budget must not end in the DLQ (defect 1.4: immediate retries exhaust the budget)");
            probe.Succeeded.Task.IsCompleted.ShouldBeTrue("the handler should succeed on its 4th call");
            probe.AttemptTimes.Count.ShouldBe(4);
            var gaps = probe.AttemptTimes.Zip(probe.AttemptTimes.Skip(1), (a, b) => b - a).ToList();
            gaps.Min().ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(150), "a real delay must separate two attempts (defect 1.4)");
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(200), names.RetryQueue(500), names.RetryQueue(1000));
        }
    }

    /// <summary>Gestionnaire scripté : échoue tant que le nombre d'appels est inférieur ou égal à <see cref="FailuresBeforeSuccess"/>.</summary>
    private sealed class ScriptedProbe(int failuresBeforeSuccess)
    {
        private int _calls;

        public int FailuresBeforeSuccess { get; set; } = failuresBeforeSuccess;

        public List<DateTime> AttemptTimes { get; } = [];

        public TaskCompletionSource Succeeded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Record()
        {
            lock (AttemptTimes)
                AttemptTimes.Add(DateTime.UtcNow);
            if (Interlocked.Increment(ref _calls) <= FailuresBeforeSuccess)
                throw new InvalidOperationException("Simulated transient handler failure.");
            Succeeded.TrySetResult();
        }
    }

    private sealed class ScriptedHandler(ScriptedProbe probe) : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
    {
        public Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
        {
            probe.Record();
            return Task.CompletedTask;
        }
    }

    /// <summary>Hôte consommateur démarré contre les conteneurs, avec idempotence persistée (comme en production).</summary>
    private sealed class ConsumerScenario : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly RabbitMQIntegrationEventConsumerHost _host;
        private bool _stopped;

        private ConsumerScenario(ServiceProvider provider, RabbitMQIntegrationEventConsumerHost host, RabbitMqTestClient client)
        {
            _provider = provider;
            _host = host;
            Client = client;
        }

        public RabbitMqTestClient Client { get; }

        public static async Task<ConsumerScenario> StartAsync(
            PostgreSqlFixture postgres, RabbitMqFixture rabbit, MessagingTestNames names, ScriptedProbe probe, params TimeSpan[] retryDelays)
        {
            var connectionString = await postgres.CreateDatabaseAsync("consumer_retry");
            await OutboxTestData.EnsureSchemaAsync(connectionString);

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(names.ToConfiguration(rabbit.ConnectionString, connectionString));
            services.AddSingleton(probe);
            services.AddDbContext<TestMessagingDbContext>(o => o.UseNpgsql(connectionString));
            services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<TestMessagingDbContext>());
            services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, ScriptedHandler>();
            services.AddIntegrationEventConsumer(b => b
                .AddSubscription<PatientCreatedIntegrationEvent>(names.Queue, names.RoutingKey)
                .WithProcessedMessageStore<ProcessedMessageStoreEfCore>()
                .WithRetryDelaysWhenAvailable(retryDelays));

            var provider = services.BuildServiceProvider();
            var host = provider.GetServices<IHostedService>().OfType<RabbitMQIntegrationEventConsumerHost>().Single();
            await host.StartAsync(CancellationToken.None);
            var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
            return new ConsumerScenario(provider, host, client);
        }

        public async Task StopAsync()
        {
            if (_stopped)
                return;
            _stopped = true;
            await _host.StopAsync(CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
            await Client.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }
}
