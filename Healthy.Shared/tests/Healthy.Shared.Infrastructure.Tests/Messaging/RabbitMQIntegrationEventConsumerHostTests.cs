using System.Diagnostics;
using System.Text;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>
/// Robustesse du consommateur : en-tête de compteur de retry hors norme et options incohérentes (REV-01-008),
/// et transfert d'une copie en échec (REV-01-019 : attente avant le <c>nack</c>, canal fermé ; REV-01-024 : arrêt de l'hôte).
/// </summary>
public sealed class RabbitMQIntegrationEventConsumerHostTests
{
    private static BasicProperties WithRetryHeader(object? value) =>
        new() { Headers = new Dictionary<string, object?> { ["x-retry-count"] = value } };

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Given_NegativeRetryCountHeader_When_Reading_Then_ReturnsZero(int header)
    {
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(WithRetryHeader(header)).ShouldBe(0);
    }

    [Fact]
    public void Given_NegativeTextualRetryCountHeader_When_Reading_Then_ReturnsZero()
    {
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(WithRetryHeader(Encoding.UTF8.GetBytes("-1"))).ShouldBe(0);
    }

    [Theory]
    [InlineData(2)]
    public void Given_ValidRetryCountHeader_When_Reading_Then_ReturnsValue(int header)
    {
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(WithRetryHeader(header)).ShouldBe(header);
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(WithRetryHeader((long)header)).ShouldBe(header);
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(WithRetryHeader(Encoding.UTF8.GetBytes(header.ToString()))).ShouldBe(header);
    }

    [Fact]
    public void Given_NoHeader_When_Reading_Then_ReturnsZero()
    {
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(new BasicProperties()).ShouldBe(0);
        RabbitMQIntegrationEventConsumerHost.ReadRetryCount(null).ShouldBe(0);
    }

    private static RabbitMQIntegrationEventConsumerHost CreateHost(
        IntegrationEventConsumerOptions options, ILogger<RabbitMQIntegrationEventConsumerHost>? logger = null, IProcessedMessageStore? store = null,
        TimeSpan? requeueDelay = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672" })
            .Build();
        var host = new RabbitMQIntegrationEventConsumerHost(
            configuration,
            Mock.Of<IServiceProvider>(),
            logger ?? NullLogger<RabbitMQIntegrationEventConsumerHost>.Instance,
            options,
            store ?? Mock.Of<IProcessedMessageStore>());
        // Sans délai fourni, le délai de production (1 s) reste celui de l'hôte.
        if (requeueDelay is { } delay)
        {
            host.RequeueDelayOnCopyFailure = delay;
        }

        return host;
    }

    /// <summary>
    /// Itération 06, Task 3, Step 5 (D23) : courtier injoignable (port fermé) au démarrage. <c>StartAsync</c> ne lève pas, ne bloque
    /// pas le démarrage de l'application, journalise un <c>Warning</c>, et <c>StopAsync</c> annule la connexion en arrière-plan proprement.
    /// </summary>
    [Fact]
    public async Task Given_BrokerUnreachable_When_Starting_Then_StartCompletesWithoutExceptionAndStopCompletes()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var closedPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var logger = new CapturingLogger<RabbitMQIntegrationEventConsumerHost>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:RabbitMQ"] = $"amqp://guest:guest@127.0.0.1:{closedPort}" })
            .Build();
        var options = new IntegrationEventConsumerOptions
        {
            Subscriptions = [new SubscriptionRegistration(typeof(PatientCreatedIntegrationEvent), "unreachable.queue", "patient.created")]
        };
        using var host = new RabbitMQIntegrationEventConsumerHost(
            configuration, Mock.Of<IServiceProvider>(), logger, options, Mock.Of<IProcessedMessageStore>());

        var stopwatch = Stopwatch.StartNew();
        await Should.NotThrowAsync(() => host.StartAsync(CancellationToken.None));
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));

        await Should.NotThrowAsync(() => host.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));
        logger.Entries.ShouldContain(e => e.Level == LogLevel.Warning && e.Message.Contains("unavailable at startup"));
        host.ConsumerChannels.ShouldBeEmpty();
    }

    [Fact]
    public void Given_EmptyRetryDelays_When_CreatingConsumerHost_Then_Throws()
    {
        var options = new IntegrationEventConsumerOptions { MaxRetryCount = 3, RetryDelays = [] };

        Should.Throw<InvalidOperationException>(() => CreateHost(options)).Message.ShouldContain("RetryDelays");
    }

    [Fact]
    public void Given_NonPositiveRetryDelay_When_CreatingConsumerHost_Then_Throws()
    {
        var options = new IntegrationEventConsumerOptions { MaxRetryCount = 3, RetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.Zero] };

        Should.Throw<InvalidOperationException>(() => CreateHost(options)).Message.ShouldContain("RetryDelays");
    }

    [Fact]
    public void Given_NoRetryAllowedAndEmptyRetryDelays_When_CreatingConsumerHost_Then_DoesNotThrow()
    {
        var options = new IntegrationEventConsumerOptions { MaxRetryCount = 0, RetryDelays = [] };

        Should.NotThrow(() => CreateHost(options).Dispose());
    }

    [Fact]
    public void Given_DefaultOptions_When_CreatingConsumerHost_Then_DoesNotThrow()
    {
        Should.NotThrow(() => CreateHost(new IntegrationEventConsumerOptions()).Dispose());
    }

    /// <summary>Journal qui conserve les entrées, pour vérifier les messages <c>Critical</c>.</summary>
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    /// <summary>
    /// REV-01-019 : copie impossible (retournée deux fois par le courtier) puis canal fermé, donc <c>nack</c> en échec.
    /// Aucune exception ne doit sortir (elle arrêterait silencieusement le consommateur), l'original n'est pas acquitté,
    /// l'attente de 1 s est respectée avant le <c>nack</c> et un journal <c>Critical</c> signale l'état.
    /// </summary>
    [Fact]
    public async Task Given_CopyReturnedTwiceAndClosedChannel_When_Forwarding_Then_NoExceptionNoAckAndCriticalLogAfterOneSecondDelay()
    {
        var logger = new CapturingLogger<RabbitMQIntegrationEventConsumerHost>();
        using var host = CreateHost(new IntegrationEventConsumerOptions(), logger);

        var channel = new Mock<IChannel>();
        channel
            .Setup(c => c.BasicPublishAsync(It.IsAny<string>(), It.IsAny<string>(), true, It.IsAny<BasicProperties>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .Throws(new PublishReturnException(1, "returned", string.Empty, "q.retry", 312, "NO_ROUTE"));
        channel
            .Setup(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Throws(new AlreadyClosedException(new ShutdownEventArgs(ShutdownInitiator.Peer, 406, "PRECONDITION_FAILED")));
        var ea = new BasicDeliverEventArgs("tag", 7, false, string.Empty, "q", new BasicProperties(), new byte[] { 1 }, CancellationToken.None);
        var redeclarations = 0;

        var stopwatch = Stopwatch.StartNew();
        await host.ForwardAsync(ea, channel.Object, "q.retry", 1, new InvalidOperationException("boom"), () => { redeclarations++; return Task.CompletedTask; });
        stopwatch.Stop();

        redeclarations.ShouldBe(1);
        channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        channel.Verify(c => c.BasicNackAsync(7, false, true, It.IsAny<CancellationToken>()), Times.Once);
        stopwatch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
        logger.Entries.Count(e => e.Level == LogLevel.Critical && e.Message.Contains("consumer of")).ShouldBe(1);
    }

    /// <summary>
    /// L'attente de 1 s précède le <c>nack</c> (REV-01-019) : quand le canal reste ouvert, le <c>nack</c> avec requeue est émis, après l'attente.
    /// </summary>
    [Fact]
    public async Task Given_CopyReturnedTwiceAndOpenChannel_When_Forwarding_Then_NackedWithRequeueAfterOneSecondDelay()
    {
        using var host = CreateHost(new IntegrationEventConsumerOptions());

        var channel = new Mock<IChannel>();
        channel
            .Setup(c => c.BasicPublishAsync(It.IsAny<string>(), It.IsAny<string>(), true, It.IsAny<BasicProperties>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .Throws(new PublishReturnException(1, "returned", string.Empty, "q.retry", 312, "NO_ROUTE"));
        var nackedAt = TimeSpan.Zero;
        var stopwatch = Stopwatch.StartNew();
        channel
            .Setup(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback(() => nackedAt = stopwatch.Elapsed)
            .Returns(ValueTask.CompletedTask);
        var ea = new BasicDeliverEventArgs("tag", 7, false, string.Empty, "q", new BasicProperties(), new byte[] { 1 }, CancellationToken.None);

        await host.ForwardAsync(ea, channel.Object, "q.retry", 1, new InvalidOperationException("boom"), () => Task.CompletedTask);

        nackedAt.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
        channel.Verify(c => c.BasicNackAsync(7, false, true, It.IsAny<CancellationToken>()), Times.Once);
        channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// REV-01-024 : l'arrêt de l'hôte pendant l'attente de 1 s interrompt l'attente et ne doit pas produire le journal
    /// <c>Critical</c> « consommateur arrêté jusqu'au redémarrage » : l'application s'arrête normalement, le courtier remet le message en file.
    /// </summary>
    [Fact]
    public async Task Given_HostStoppedDuringRequeueDelay_When_Forwarding_Then_DelayInterruptedAndNoStoppedConsumerCriticalLog()
    {
        var logger = new CapturingLogger<RabbitMQIntegrationEventConsumerHost>();
        // Attente portée à 60 s pour ce test : non interrompue, elle dépasserait largement la borne de 15 s ci-dessous. L'écart (45 s) rend
        // le test indépendant de la charge du runner, contrairement à l'ancienne borne de 900 ms pour une attente de 1 s (échecs en CI,
        // 1 262 ms constatées le 08/12/2026 sous collecte de couverture).
        using var host = CreateHost(new IntegrationEventConsumerOptions(), logger, requeueDelay: TimeSpan.FromSeconds(60));

        var channel = new Mock<IChannel>();
        channel
            .Setup(c => c.BasicPublishAsync(It.IsAny<string>(), It.IsAny<string>(), true, It.IsAny<BasicProperties>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .Throws(new PublishReturnException(1, "returned", string.Empty, "q.retry", 312, "NO_ROUTE"));
        channel
            .Setup(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Throws(new AlreadyClosedException(new ShutdownEventArgs(ShutdownInitiator.Application, 200, "host stopping")));
        var ea = new BasicDeliverEventArgs("tag", 7, false, string.Empty, "q", new BasicProperties(), new byte[] { 1 }, CancellationToken.None);

        var forwarding = host.ForwardAsync(ea, channel.Object, "q.retry", 1, new InvalidOperationException("boom"), () => Task.CompletedTask);
        await Task.Delay(100);
        await host.StopAsync(CancellationToken.None);
        var completed = await Task.WhenAny(forwarding, Task.Delay(TimeSpan.FromSeconds(15)));

        completed.ShouldBeSameAs(forwarding, "the requeue delay was not interrupted by StopAsync");
        await forwarding;
        channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        logger.Entries.Count(e => e.Level == LogLevel.Critical && e.Message.Contains("consumer of")).ShouldBe(0);
        logger.Entries.Count(e => e.Level == LogLevel.Information && e.Message.Contains("host is stopping")).ShouldBe(1);
    }

    // ---- REV-02-001 : claim « en cours » / « traité » et indisponibilité du store ----

    private static readonly SubscriptionRegistration Subscription = new(typeof(PatientCreatedIntegrationEvent), "q", "patient.created");

    private static BasicDeliverEventArgs Delivery(int retryCount = 0, string body = "{\"patientId\":\"3f2504e0-4f89-41d3-9a0c-0305e82c3301\"}") =>
        new("tag", 7, false, string.Empty, "q",
            new BasicProperties
            {
                MessageId = "msg-1",
                Headers = retryCount > 0 ? new Dictionary<string, object?> { ["x-retry-count"] = retryCount } : null
            },
            Encoding.UTF8.GetBytes(body), CancellationToken.None);

    /// <summary>Canal simulé qui enregistre les publications (file cible et en-tête <c>x-retry-count</c>).</summary>
    private static (Mock<IChannel> Channel, List<(string RoutingKey, object? RetryCount)> Published) CreateChannel()
    {
        var published = new List<(string, object?)>();
        var channel = new Mock<IChannel>();
        channel
            .Setup(c => c.BasicPublishAsync(It.IsAny<string>(), It.IsAny<string>(), true, It.IsAny<BasicProperties>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, bool, BasicProperties, ReadOnlyMemory<byte>, CancellationToken>((_, routingKey, _, properties, _, _) =>
                published.Add((routingKey, properties.Headers?["x-retry-count"])))
            .Returns(ValueTask.CompletedTask);
        return (channel, published);
    }

    private static Mock<IProcessedMessageStore> StoreReturning(ClaimResult result)
    {
        var store = new Mock<IProcessedMessageStore>();
        store.Setup(s => s.TryClaimAsync(It.IsAny<string>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return store;
    }

    /// <summary>
    /// Un claim « en cours » (instance tuée, ou autre instance au travail) ne doit pas faire acquitter le message sans traitement :
    /// une copie part dans la file de retry du premier palier, avec le même <c>x-retry-count</c> (budget non consommé), puis l'original est
    /// acquitté parce que la copie est confirmée. Le handler n'est pas appelé et le claim n'est pas libéré.
    /// </summary>
    [Fact]
    public async Task Given_ClaimInProgress_When_MessageReceived_Then_CopiedToFirstRetryQueueWithSameRetryCount()
    {
        var store = StoreReturning(ClaimResult.InProgress);
        using var host = CreateHost(new IntegrationEventConsumerOptions(), store: store.Object);
        var (channel, published) = CreateChannel();

        await host.OnMessageReceivedAsync(Subscription, Delivery(retryCount: 2), channel.Object);

        published.ShouldBe([("q.retry.5000ms", (object?)2)]);
        channel.Verify(c => c.BasicAckAsync(7, false, It.IsAny<CancellationToken>()), Times.Once);
        store.Verify(s => s.RemoveClaimAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        store.Verify(s => s.MarkProcessedAsync(It.IsAny<string>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Sans palier de retry configuré, un message « en cours » est rejeté avec requeue après un délai borné, jamais acquitté.</summary>
    [Fact]
    public async Task Given_ClaimInProgressAndNoRetryTier_When_MessageReceived_Then_NackedWithRequeueAndNeverAcknowledged()
    {
        var store = StoreReturning(ClaimResult.InProgress);
        using var host = CreateHost(new IntegrationEventConsumerOptions { MaxRetryCount = 0, RetryDelays = [] }, store: store.Object);
        var (channel, published) = CreateChannel();

        var stopwatch = Stopwatch.StartNew();
        await host.OnMessageReceivedAsync(Subscription, Delivery(), channel.Object);
        stopwatch.Stop();

        published.ShouldBeEmpty();
        channel.Verify(c => c.BasicNackAsync(7, false, true, It.IsAny<CancellationToken>()), Times.Once);
        channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        stopwatch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
    }

    /// <summary>Un message déjà « traité » est acquitté sans copie ni traitement.</summary>
    [Fact]
    public async Task Given_AlreadyProcessed_When_MessageReceived_Then_AcknowledgedWithoutCopy()
    {
        var store = StoreReturning(ClaimResult.AlreadyProcessed);
        using var host = CreateHost(new IntegrationEventConsumerOptions(), store: store.Object);
        var (channel, published) = CreateChannel();

        await host.OnMessageReceivedAsync(Subscription, Delivery(), channel.Object);

        published.ShouldBeEmpty();
        channel.Verify(c => c.BasicAckAsync(7, false, It.IsAny<CancellationToken>()), Times.Once);
        channel.Verify(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Magasin indisponible au claim : ni acquittement ni exception ; rejet avec requeue après un délai borné, aucune copie.</summary>
    [Fact]
    public async Task Given_StoreThrowsOnClaim_When_MessageReceived_Then_NackedWithRequeueAndNotAcknowledged()
    {
        var store = new Mock<IProcessedMessageStore>();
        store.Setup(s => s.TryClaimAsync(It.IsAny<string>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));
        using var host = CreateHost(new IntegrationEventConsumerOptions(), store: store.Object);
        var (channel, published) = CreateChannel();

        var stopwatch = Stopwatch.StartNew();
        await Should.NotThrowAsync(() => host.OnMessageReceivedAsync(Subscription, Delivery(), channel.Object));
        stopwatch.Stop();

        published.ShouldBeEmpty();
        channel.Verify(c => c.BasicNackAsync(7, false, true, It.IsAny<CancellationToken>()), Times.Once);
        channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        stopwatch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
    }

    /// <summary>
    /// Échec du traitement puis <c>RemoveClaimAsync</c> en échec (base indisponible) : l'exception ne sort pas et la copie en retry est
    /// quand même publiée (compteur incrémenté) ; le claim expirera seul (REV-02-001).
    /// </summary>
    [Fact]
    public async Task Given_RemoveClaimThrowsAfterHandlerFailure_When_MessageReceived_Then_StillCopiedToRetryQueue()
    {
        var store = StoreReturning(ClaimResult.Claimed);
        store.Setup(s => s.RemoveClaimAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));
        using var host = CreateHost(new IntegrationEventConsumerOptions(), store: store.Object);
        var (channel, published) = CreateChannel();

        // L'hôte n'est pas démarré : la table des gestionnaires est vide, le traitement échoue donc par une exception ordinaire.
        await Should.NotThrowAsync(() => host.OnMessageReceivedAsync(Subscription, Delivery(), channel.Object));

        published.ShouldBe([("q.retry.5000ms", (object?)1)]);
        channel.Verify(c => c.BasicAckAsync(7, false, It.IsAny<CancellationToken>()), Times.Once);
        store.Verify(s => s.RemoveClaimAsync("msg-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Même garantie sur le chemin DLQ : message illisible, <c>RemoveClaimAsync</c> en échec, la copie part quand même en DLQ.</summary>
    [Fact]
    public async Task Given_RemoveClaimThrowsOnUnreadableMessage_When_MessageReceived_Then_StillCopiedToDeadLetterQueue()
    {
        var store = StoreReturning(ClaimResult.Claimed);
        store.Setup(s => s.RemoveClaimAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));
        using var host = CreateHost(new IntegrationEventConsumerOptions(), store: store.Object);
        var (channel, published) = CreateChannel();

        await Should.NotThrowAsync(() => host.OnMessageReceivedAsync(Subscription, Delivery(body: "not json"), channel.Object));

        published.Select(p => p.RoutingKey).ShouldBe(["q.dlq"]);
        channel.Verify(c => c.BasicAckAsync(7, false, It.IsAny<CancellationToken>()), Times.Once);
    }
}
