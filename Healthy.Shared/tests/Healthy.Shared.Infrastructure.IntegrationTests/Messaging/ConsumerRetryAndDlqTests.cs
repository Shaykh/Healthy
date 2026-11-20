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

    /// <summary>
    /// D10 (REV-01-010) : un échec permanent appelle le gestionnaire au plus <c>MaxRetryCount + 1</c> fois (4 avec la valeur par défaut),
    /// puis le message arrive en DLQ avec <c>x-retry-count</c> égal à 3.
    /// </summary>
    [Fact]
    public async Task Given_PermanentHandlerFailure_When_RetriesExhausted_Then_HandlerCalledMaxRetryPlusOneTimesAndMessageInDlq()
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

            var deadLettered = await scenario.Client.GetMessageAsync(names.DeadLetterQueue, TimeSpan.FromSeconds(5));
            deadLettered.ShouldNotBeNull();
            probe.AttemptTimes.Count.ShouldBe(4, "the handler is called MaxRetryCount + 1 times (D10)");
            HeaderInt(deadLettered, "x-retry-count").ShouldBe(3);
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// D11 (REV-01-010) : un message illisible part directement en DLQ, sans appel du gestionnaire ni passage par une file de retry,
    /// avec <c>x-retry-count</c> égal à 0 et <c>x-last-error</c> renseigné.
    /// </summary>
    [Fact]
    public async Task Given_UnreadableBody_When_Consumed_Then_MessageGoesToDlqWithoutRetry()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: 0);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(100));
        try
        {
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey, "this is { not json", Guid.NewGuid().ToString());

            await Eventually.AssertAsync(async () => await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue) >= 1, Timeout);

            (await scenario.Client.GetQueueDepthAsync(names.RetryQueue(100))).ShouldBe(0u, "an unreadable message must not go through a retry queue");
            var deadLettered = await scenario.Client.GetMessageAsync(names.DeadLetterQueue, TimeSpan.FromSeconds(5));
            deadLettered.ShouldNotBeNull();
            probe.AttemptTimes.Count.ShouldBe(0, "the handler must never be called for an unreadable message");
            HeaderInt(deadLettered, "x-retry-count").ShouldBe(0);
            HeaderText(deadLettered, "x-last-error").ShouldNotBeNullOrWhiteSpace();
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// Risque « files existantes avec des arguments différents » (REV-01-010) : les files principale et DLQ créées par la version
    /// précédente (DLX historique) existent déjà ; le démarrage de l'hôte ne doit pas échouer en <c>PRECONDITION_FAILED</c>.
    /// </summary>
    [Fact]
    public async Task Given_ExistingQueuesFromPreviousVersion_When_ConsumerStarts_Then_NoPreconditionFailed()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: 0);
        ConsumerScenario? scenario = null;
        try
        {
            scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe,
                prepare: async client =>
                {
                    // Arguments historiques de la version précédente : DLX healthy.dlx, clé de routage = nom de la DLQ.
                    await client.DeclareQueueAsync(names.DeadLetterQueue);
                    await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey, new Dictionary<string, object?>
                    {
                        ["x-dead-letter-exchange"] = "healthy.dlx",
                        ["x-dead-letter-routing-key"] = names.DeadLetterQueue
                    });
                },
                retryDelays: [TimeSpan.FromMilliseconds(100)]);

            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }),
                Guid.NewGuid().ToString());
            var succeeded = await Task.WhenAny(probe.Succeeded.Task, Task.Delay(TimeSpan.FromSeconds(10)));
            (succeeded == probe.Succeeded.Task).ShouldBeTrue("the host must consume normally from the pre-existing queue");
        }
        finally
        {
            if (scenario is not null)
            {
                await scenario.StopAsync();
                await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
                await scenario.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// REV-01-002 puis REV-01-015 : si la file de retry cible n'existe pas (supprimée à la main, ancienne configuration), la copie
    /// publiée avec <c>mandatory: true</c> est renvoyée par le courtier ; l'hôte redéclare la file et retente la copie une fois.
    /// Le message n'est pas perdu et le gestionnaire est appelé exactement <c>MaxRetryCount + 1</c> fois (D10), au lieu de boucler.
    /// </summary>
    [Fact]
    public async Task Given_MissingRetryQueue_When_HandlerFails_Then_QueueIsRecreatedAndHandlerCalledMaxRetryPlusOneTimes()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: int.MaxValue);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(100));
        try
        {
            await scenario.Client.DeleteQueueAsync(names.RetryQueue(100));

            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }),
                Guid.NewGuid().ToString());

            await Eventually.AssertAsync(async () => await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue) == 1, Timeout);
            await Task.Delay(TimeSpan.FromSeconds(2)); // laisse à une éventuelle boucle le temps de rappeler le gestionnaire

            probe.AttemptTimes.Count.ShouldBe(4, "the handler must be called MaxRetryCount + 1 times, not in an unbounded loop (D10)");
            (await scenario.Client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
            (await scenario.Client.GetQueueDepthAsync(names.RetryQueue(100))).ShouldBe(0u, "the retry queue must have been recreated (passive declare must succeed)");
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// REV-01-015 : même garantie quand c'est la DLQ qui est absente à l'épuisement des retries : l'hôte redéclare la DLQ (et sa liaison),
    /// la copie y arrive, et le gestionnaire n'a été appelé que <c>MaxRetryCount + 1</c> fois.
    /// </summary>
    [Fact]
    public async Task Given_MissingDeadLetterQueue_When_RetriesExhausted_Then_DlqIsRecreatedAndHandlerCalledMaxRetryPlusOneTimes()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: int.MaxValue);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(100));
        try
        {
            await scenario.Client.DeleteQueueAsync(names.DeadLetterQueue);

            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }),
                Guid.NewGuid().ToString());

            // Pas de sondage passif de la DLQ avant sa recréation : une file absente ferme le canal du client de test (404).
            await Eventually.AssertAsync(() => Task.FromResult(probe.AttemptTimes.Count >= 4), Timeout);
            await Task.Delay(TimeSpan.FromSeconds(2)); // laisse à une éventuelle boucle le temps de rappeler le gestionnaire
            (await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue)).ShouldBe(1u, "the DLQ must have been recreated and hold the copy");

            probe.AttemptTimes.Count.ShouldBe(4, "the handler must be called MaxRetryCount + 1 times, not in an unbounded loop (D10)");
            (await scenario.Client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u);
            var deadLettered = await scenario.Client.GetMessageAsync(names.DeadLetterQueue, TimeSpan.FromSeconds(5));
            deadLettered.ShouldNotBeNull();
            HeaderInt(deadLettered, "x-retry-count").ShouldBe(3);
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// REV-01-009 : si <c>MarkProcessed</c> échoue après un gestionnaire réussi, le gestionnaire ne doit pas être rappelé
    /// (ni claim supprimé, ni retry) : l'effet métier ne doit pas être dupliqué.
    /// </summary>
    [Fact]
    public async Task Given_HandlerSucceededButMarkProcessedFails_When_Consuming_Then_HandlerIsNotInvokedAgain()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: 0);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe,
            prepare: null,
            retryDelays: [TimeSpan.FromMilliseconds(100)],
            decorateStore: store => new FailingMarkProcessedStore(store));
        try
        {
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }),
                Guid.NewGuid().ToString());

            await Eventually.AssertAsync(() => Task.FromResult(probe.Succeeded.Task.IsCompleted), Timeout);
            await Task.Delay(TimeSpan.FromSeconds(2)); // laisse à un retry fautif (délai 100 ms) le temps de rappeler le gestionnaire

            probe.AttemptTimes.Count.ShouldBe(1, "the handler already succeeded: a MarkProcessed failure must not trigger a retry");
            (await scenario.Client.GetQueueDepthAsync(names.Queue)).ShouldBe(0u, "the message must be acknowledged");
            (await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue)).ShouldBe(0u);
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// D5 (tâche 6) : un <see cref="PermanentIntegrationEventException"/> envoie le message directement en DLQ, sans retry (gestionnaire appelé
    /// une seule fois, <c>x-retry-count</c> égal à 0, <c>x-last-error</c> renseigné), et libère le claim : un rejeu du même <c>MessageId</c> est retraité.
    /// </summary>
    [Fact]
    public async Task Given_PermanentFailure_When_Consumed_Then_StraightToDlqWithoutRetryAndClaimReleased()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: int.MaxValue) { PermanentFailure = true };
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(100));
        try
        {
            var messageId = Guid.NewGuid().ToString();
            var body = IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() });
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey, body, messageId);

            await Eventually.AssertAsync(async () => await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue) >= 1, Timeout);

            (await scenario.Client.GetQueueDepthAsync(names.RetryQueue(100))).ShouldBe(0u, "a permanent failure must not go through a retry queue");
            probe.AttemptTimes.Count.ShouldBe(1, "the handler is called once: no retry for a permanent failure");
            var deadLettered = await scenario.Client.GetMessageAsync(names.DeadLetterQueue, TimeSpan.FromSeconds(5));
            deadLettered.ShouldNotBeNull();
            HeaderInt(deadLettered, "x-retry-count").ShouldBe(0);
            HeaderText(deadLettered, "x-last-error").ShouldNotBeNull().ShouldContain("Simulated permanent handler failure.");

            // Le claim est libéré avant la DLQ : un rejeu du même MessageId est retraité.
            probe.FailuresBeforeSuccess = 0;
            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey, body, messageId);
            var succeeded = await Task.WhenAny(probe.Succeeded.Task, Task.Delay(TimeSpan.FromSeconds(10)));
            (succeeded == probe.Succeeded.Task).ShouldBeTrue("the claim must be released before the DLQ so a replay is handled");
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(100));
        }
    }

    /// <summary>
    /// REV-02-001 : un claim « en cours » non expiré (instance tuée avant la fin du traitement) ne doit pas faire acquitter la redélivrance
    /// sans traitement. Le message est rendu par la file de retry (sans consommer le budget de tentatives) et le gestionnaire est appelé
    /// une seule fois, après l'expiration du claim.
    /// </summary>
    [Fact]
    public async Task Given_ActiveUnprocessedClaim_When_MessageRedelivered_Then_NotAcknowledgedAndProcessedAfterClaimExpiry()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: 0);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(500));
        try
        {
            var messageId = Guid.NewGuid().ToString();
            await scenario.InsertStoreRowAsync(messageId, processed: false, expiresInSeconds: 3);

            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }), messageId);

            await Task.Delay(TimeSpan.FromSeconds(1));
            probe.AttemptTimes.Count.ShouldBe(0, "the claim is still active: the message must not be processed yet");
            probe.Succeeded.Task.IsCompleted.ShouldBeFalse();

            var succeeded = await Task.WhenAny(probe.Succeeded.Task, Task.Delay(TimeSpan.FromSeconds(15)));
            (succeeded == probe.Succeeded.Task).ShouldBeTrue("the message must come back and be processed once the claim has expired (it must not be acknowledged without processing)");
            probe.AttemptTimes.Count.ShouldBe(1);
            (await scenario.Client.GetQueueDepthAsync(names.DeadLetterQueue)).ShouldBe(0u, "an in-progress message does not consume the retry budget");
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(500));
        }
    }

    /// <summary>REV-02-001 : un message déjà « traité » (non expiré) est acquitté sans traitement.</summary>
    [Fact]
    public async Task Given_ProcessedMessage_When_MessageRedelivered_Then_AcknowledgedWithoutProcessing()
    {
        var names = MessagingTestNames.Create();
        var probe = new ScriptedProbe(failuresBeforeSuccess: 0);
        await using var scenario = await ConsumerScenario.StartAsync(postgres, rabbit, names, probe, TimeSpan.FromMilliseconds(500));
        try
        {
            var messageId = Guid.NewGuid().ToString();
            await scenario.InsertStoreRowAsync(messageId, processed: true, expiresInSeconds: 3600);

            await scenario.Client.PublishRawAsync(names.Exchange, names.RoutingKey,
                IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid() }), messageId);

            await Eventually.AssertAsync(async () => await scenario.Client.GetQueueDepthAsync(names.Queue) == 0u, TimeSpan.FromSeconds(10));
            await Task.Delay(TimeSpan.FromSeconds(1));
            probe.AttemptTimes.Count.ShouldBe(0, "a processed message is acknowledged without calling the handler");
            (await scenario.Client.GetQueueDepthAsync(names.RetryQueue(500))).ShouldBe(0u);
        }
        finally
        {
            await scenario.StopAsync();
            await scenario.Client.CleanupAsync(names.Exchange, names.Queue, names.DeadLetterQueue, names.RetryQueue(500));
        }
    }

    private static int HeaderInt(ReceivedMessage message, string name) =>
        message.Properties.Headers!.TryGetValue(name, out var value)
            ? value switch
            {
                int i => i,
                long l => (int)l,
                byte[] bytes => int.Parse(System.Text.Encoding.UTF8.GetString(bytes)),
                _ => throw new InvalidOperationException($"Unexpected header type for {name}.")
            }
            : throw new InvalidOperationException($"Header {name} is missing.");

    private static string? HeaderText(ReceivedMessage message, string name) =>
        message.Properties.Headers!.TryGetValue(name, out var value)
            ? value is byte[] bytes ? System.Text.Encoding.UTF8.GetString(bytes) : value?.ToString()
            : null;

    /// <summary>Magasin d'idempotence décoré : le premier <c>MarkProcessed</c> échoue (base indisponible juste après le gestionnaire).</summary>
    private sealed class FailingMarkProcessedStore(IProcessedMessageStore inner) : IProcessedMessageStore
    {
        private int _markProcessedCalls;

        public Task<bool> HasBeenProcessedAsync(string messageId, CancellationToken cancellationToken = default) =>
            inner.HasBeenProcessedAsync(messageId, cancellationToken);

        public Task<ClaimResult> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default) =>
            inner.TryClaimAsync(messageId, ttl, cancellationToken);

        public Task RemoveClaimAsync(string messageId, CancellationToken cancellationToken = default) =>
            inner.RemoveClaimAsync(messageId, cancellationToken);

        public Task MarkProcessedAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _markProcessedCalls) == 1)
                throw new InvalidOperationException("Simulated MarkProcessed failure.");
            return inner.MarkProcessedAsync(messageId, ttl, cancellationToken);
        }
    }

    /// <summary>Gestionnaire scripté : échoue tant que le nombre d'appels est inférieur ou égal à <see cref="FailuresBeforeSuccess"/>.</summary>
    private sealed class ScriptedProbe(int failuresBeforeSuccess)
    {
        private int _calls;

        public int FailuresBeforeSuccess { get; set; } = failuresBeforeSuccess;

        /// <summary>Si vrai, l'échec simulé est définitif (<see cref="PermanentIntegrationEventException"/>) : DLQ directe, sans retry (D5).</summary>
        public bool PermanentFailure { get; set; }

        public List<DateTime> AttemptTimes { get; } = [];

        public TaskCompletionSource Succeeded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Record()
        {
            lock (AttemptTimes)
                AttemptTimes.Add(DateTime.UtcNow);
            if (Interlocked.Increment(ref _calls) <= FailuresBeforeSuccess)
                throw PermanentFailure
                    ? new PermanentIntegrationEventException("Simulated permanent handler failure.")
                    : new InvalidOperationException("Simulated transient handler failure.");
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

        private ConsumerScenario(ServiceProvider provider, RabbitMQIntegrationEventConsumerHost host, RabbitMqTestClient client, string connectionString)
        {
            _provider = provider;
            _host = host;
            Client = client;
            ConnectionString = connectionString;
        }

        public RabbitMqTestClient Client { get; }

        /// <summary>Chaîne de connexion de la base du scénario (pour préparer ou lire l'état du magasin d'idempotence).</summary>
        public string ConnectionString { get; }

        /// <summary>
        /// Insère à la main une ligne du magasin d'idempotence : un claim « en cours » (<c>ProcessedAtUtc</c> nul) ou un message « traité »,
        /// qui expire dans <paramref name="expiresInSeconds"/> secondes (horloge de la base).
        /// </summary>
        public async Task InsertStoreRowAsync(string messageId, bool processed, int expiresInSeconds)
        {
            var dbOptions = new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(ConnectionString).Options;
            await using var db = new TestMessagingDbContext(dbOptions);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO \"ProcessedIntegrationMessages\" (\"MessageId\", \"ProcessedAtUtc\", \"ExpiresAtUtc\") VALUES ({0}, CASE WHEN {1} THEN now() ELSE NULL END, now() + make_interval(secs => {2}))",
                messageId, processed, (double)expiresInSeconds);
        }

        public static Task<ConsumerScenario> StartAsync(
            PostgreSqlFixture postgres, RabbitMqFixture rabbit, MessagingTestNames names, ScriptedProbe probe, params TimeSpan[] retryDelays) =>
            StartAsync(postgres, rabbit, names, probe, prepare: null, retryDelays, decorateStore: null);

        /// <param name="prepare">Étape exécutée avant le démarrage de l'hôte (par exemple déclarer des files préexistantes).</param>
        /// <param name="decorateStore">Décore le magasin d'idempotence réel (injection d'un échec).</param>
        public static async Task<ConsumerScenario> StartAsync(
            PostgreSqlFixture postgres, RabbitMqFixture rabbit, MessagingTestNames names, ScriptedProbe probe,
            Func<RabbitMqTestClient, Task>? prepare, TimeSpan[] retryDelays, Func<IProcessedMessageStore, IProcessedMessageStore>? decorateStore = null)
        {
            var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
            if (prepare is not null)
                await prepare(client);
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
                .WithRetryDelays(retryDelays));
            if (decorateStore is not null)
            {
                // La dernière inscription l'emporte : le décorateur enveloppe le magasin EF réel.
                services.AddSingleton<IProcessedMessageStore>(sp =>
                    decorateStore(ActivatorUtilities.CreateInstance<ProcessedMessageStoreEfCore>(sp)));
            }

            var provider = services.BuildServiceProvider();
            var host = provider.GetServices<IHostedService>().OfType<RabbitMQIntegrationEventConsumerHost>().Single();
            await host.StartAsync(CancellationToken.None);
            return new ConsumerScenario(provider, host, client, connectionString);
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
