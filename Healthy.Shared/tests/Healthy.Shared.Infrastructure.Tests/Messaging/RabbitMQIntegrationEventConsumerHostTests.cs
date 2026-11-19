using System.Diagnostics;
using System.Text;
using Healthy.Shared.Infrastructure.Messaging;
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
        IntegrationEventConsumerOptions options, ILogger<RabbitMQIntegrationEventConsumerHost>? logger = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672" })
            .Build();
        return new RabbitMQIntegrationEventConsumerHost(
            configuration,
            Mock.Of<IServiceProvider>(),
            logger ?? NullLogger<RabbitMQIntegrationEventConsumerHost>.Instance,
            options,
            Mock.Of<IProcessedMessageStore>());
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
        using var host = CreateHost(new IntegrationEventConsumerOptions(), logger);

        var channel = new Mock<IChannel>();
        channel
            .Setup(c => c.BasicPublishAsync(It.IsAny<string>(), It.IsAny<string>(), true, It.IsAny<BasicProperties>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .Throws(new PublishReturnException(1, "returned", string.Empty, "q.retry", 312, "NO_ROUTE"));
        channel
            .Setup(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Throws(new AlreadyClosedException(new ShutdownEventArgs(ShutdownInitiator.Application, 200, "host stopping")));
        var ea = new BasicDeliverEventArgs("tag", 7, false, string.Empty, "q", new BasicProperties(), new byte[] { 1 }, CancellationToken.None);

        var stopwatch = Stopwatch.StartNew();
        var forwarding = host.ForwardAsync(ea, channel.Object, "q.retry", 1, new InvalidOperationException("boom"), () => Task.CompletedTask);
        await Task.Delay(100);
        await host.StopAsync(CancellationToken.None);
        await forwarding;
        stopwatch.Stop();

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(700));
        channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        logger.Entries.Count(e => e.Level == LogLevel.Critical && e.Message.Contains("consumer of")).ShouldBe(0);
        logger.Entries.Count(e => e.Level == LogLevel.Information && e.Message.Contains("host is stopping")).ShouldBe(1);
    }
}
