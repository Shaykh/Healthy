using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Outbox;

/// <summary>
/// Garde de bail du processeur d'outbox (décision D5, défaut 1.6) : passé la moitié du bail, le lot est interrompu
/// sans publier les lignes restantes, qui seront reprises à l'expiration du bail.
/// </summary>
public sealed class OutboxProcessorLeaseGuardTests
{
    private static OutboxMessageRecord Record() => new(Guid.NewGuid(), "ex", "rk", "{}");

    private static (OutboxProcessorHostedService Processor, Mock<IOutboxStore> Store, Mock<IMessagePublisher> Publisher) Create(
        OutboxProcessorOptions options, IReadOnlyList<OutboxMessageRecord> claimed)
    {
        var store = new Mock<IOutboxStore>();
        store.Setup(s => s.ClaimPendingAsync(It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(claimed);
        var publisher = new Mock<IMessagePublisher>();

        var services = new ServiceCollection();
        services.AddScoped(_ => store.Object);
        services.AddSingleton(publisher.Object);
        var provider = services.BuildServiceProvider();
        var processor = new OutboxProcessorHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(), Options.Create(options), NullLogger<OutboxProcessorHostedService>.Instance);
        return (processor, store, publisher);
    }

    private static void SetupPublish(Mock<IMessagePublisher> publisher, Func<Task> behavior) =>
        publisher.Setup(p => p.PublishJsonAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns(behavior);

    [Fact]
    public async Task Given_LeaseHalfElapsed_When_ProcessingBatch_Then_RemainingMessagesAreNotPublished()
    {
        var records = new[] { Record(), Record(), Record() };
        var (processor, store, publisher) = Create(new OutboxProcessorOptions { LeaseSeconds = 1, IntervalSeconds = 60 }, records);
        var firstProcessed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // The first publication lasts longer than half of the 1 s lease.
        SetupPublish(publisher, () => Task.Delay(TimeSpan.FromMilliseconds(700)));
        store.Setup(s => s.MarkProcessedAsync(records[0].Id, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback(() => firstProcessed.TrySetResult());

        await ((IHostedService)processor).StartAsync(CancellationToken.None);
        try
        {
            await firstProcessed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await Task.Delay(300); // time during which a faulty guard would have published the next row
        }
        finally
        {
            await ((IHostedService)processor).StopAsync(CancellationToken.None);
        }

        publisher.Verify(
            p => p.PublishJsonAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Once);
        store.Verify(s => s.MarkProcessedAsync(records[1].Id, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        store.Verify(s => s.MarkFailedAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_FastPublications_When_ProcessingBatch_Then_AllMessagesArePublished()
    {
        var records = new[] { Record(), Record(), Record() };
        var (processor, store, publisher) = Create(new OutboxProcessorOptions { LeaseSeconds = 60, IntervalSeconds = 60 }, records);
        var lastProcessed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        SetupPublish(publisher, () => Task.CompletedTask);
        store.Setup(s => s.MarkProcessedAsync(records[2].Id, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback(() => lastProcessed.TrySetResult());

        await ((IHostedService)processor).StartAsync(CancellationToken.None);
        try
        {
            await lastProcessed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            await ((IHostedService)processor).StopAsync(CancellationToken.None);
        }

        publisher.Verify(
            p => p.PublishJsonAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Exactly(3));
    }

    /// <summary>
    /// REV-01-001 : la durée d'<b>une</b> publication est bornée à la moitié du bail. Un producteur qui n'aboutit pas est annulé
    /// (jeton), la ligne n'est pas marquée en échec (elle sera reprise à l'expiration du bail) et le lot s'arrête.
    /// </summary>
    [Fact]
    public async Task Given_PublicationOutlastingHalfLease_When_ProcessingBatch_Then_PublicationIsCancelledAndRowNotMarkedFailed()
    {
        var records = new[] { Record(), Record() };
        var (processor, store, publisher) = Create(new OutboxProcessorOptions { LeaseSeconds = 1, IntervalSeconds = 60 }, records);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        publisher.Setup(p => p.PublishJsonAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, string _, string _, string? _, CancellationToken token) =>
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                catch (OperationCanceledException)
                {
                    cancelled.TrySetResult();
                    throw;
                }
            });

        await ((IHostedService)processor).StartAsync(CancellationToken.None);
        try
        {
            var outcome = await Task.WhenAny(cancelled.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            (outcome == cancelled.Task).ShouldBeTrue("a publication outlasting half of the lease must be cancelled");
            await Task.Delay(300); // temps pendant lequel une garde défaillante marquerait la ligne en échec ou publierait la suivante
        }
        finally
        {
            await ((IHostedService)processor).StopAsync(CancellationToken.None);
        }

        store.Verify(s => s.MarkFailedAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        store.Verify(s => s.MarkProcessedAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        publisher.Verify(
            p => p.PublishJsonAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Given_NonPositiveLeaseSeconds_When_CreatingProcessor_Then_Throws(int leaseSeconds)
    {
        Action act = () => Create(new OutboxProcessorOptions { LeaseSeconds = leaseSeconds }, []);

        act.ShouldThrow<InvalidOperationException>().Message.ShouldContain("LeaseSeconds");
    }
}
