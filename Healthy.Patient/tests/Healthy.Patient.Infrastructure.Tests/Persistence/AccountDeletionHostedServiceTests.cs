using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Deletion;
using Healthy.Patient.Domain.Repositories;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Patient.Infrastructure.Tests.Persistence;

/// <summary>La fournée de suppressions de comptes échus : un compte par portée et par contexte patient, un échec n'arrête pas les suivants.</summary>
public sealed class AccountDeletionHostedServiceTests
{
    private readonly Mock<IDueAccountDeletions> _due = new();
    private readonly Mock<IEstablishmentContextAccessor> _contextAccessor = new();
    private readonly Mock<IDisposable> _contextScope = new();
    private readonly AccountDeletionHostedService _sut;

    public AccountDeletionHostedServiceTests()
    {
        _contextAccessor.Setup(a => a.Use(null, It.IsAny<Guid?>())).Returns(_contextScope.Object);

        var processor = new AccountDeletionProcessor(
            _due.Object,
            Mock.Of<IPatientAccountRepository>(),
            Mock.Of<IOutboxWriter>(),
            Mock.Of<IUnitOfWork>(),
            TimeProvider.System,
            NullLogger<AccountDeletionProcessor>.Instance,
            Mock.Of<IFavoriteRepository>());

        var services = new ServiceCollection();
        services.AddSingleton(_due.Object);
        services.AddSingleton(processor);

        _sut = new AccountDeletionHostedService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            _contextAccessor.Object,
            TimeProvider.System,
            NullLogger<AccountDeletionHostedService>.Instance);
    }

    private void SetupDue(params Guid[] ids) =>
        _due.Setup(d => d.ListDueAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(ids);

    private void SetupProcessing(Guid id, bool processed) =>
        _due.Setup(d => d.TryProcessAsync(id, It.IsAny<DateTime>(), It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>())).ReturnsAsync(processed);

    [Fact]
    public async Task Given_NoDueAccount_When_RunningOnce_Then_NothingIsDeleted()
    {
        SetupDue();

        var deleted = await _sut.RunOnceAsync(CancellationToken.None);

        deleted.ShouldBe(0);
        _contextAccessor.Verify(a => a.Use(It.IsAny<Guid?>(), It.IsAny<Guid?>()), Times.Never);
    }

    [Fact]
    public async Task Given_TwoDueAccounts_When_RunningOnce_Then_EachIsProcessedUnderItsOwnPatientContext()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        SetupDue(first, second);
        SetupProcessing(first, true);
        SetupProcessing(second, true);

        var deleted = await _sut.RunOnceAsync(CancellationToken.None);

        deleted.ShouldBe(2);
        _contextAccessor.Verify(a => a.Use(null, first), Times.Once);
        _contextAccessor.Verify(a => a.Use(null, second), Times.Once);
        _contextScope.Verify(s => s.Dispose(), Times.Exactly(2));
    }

    [Fact]
    public async Task Given_AccountTakenByAnotherInstance_When_RunningOnce_Then_ItIsNotCounted()
    {
        var taken = Guid.NewGuid();
        var mine = Guid.NewGuid();
        SetupDue(taken, mine);
        SetupProcessing(taken, false);
        SetupProcessing(mine, true);

        var deleted = await _sut.RunOnceAsync(CancellationToken.None);

        deleted.ShouldBe(1);
    }

    [Fact]
    public async Task Given_FailingAccount_When_RunningOnce_Then_NextAccountIsStillProcessed()
    {
        var failing = Guid.NewGuid();
        var healthy = Guid.NewGuid();
        SetupDue(failing, healthy);
        _due.Setup(d => d.TryProcessAsync(failing, It.IsAny<DateTime>(), It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        SetupProcessing(healthy, true);

        var deleted = await _sut.RunOnceAsync(CancellationToken.None);

        deleted.ShouldBe(1);
    }

    [Fact]
    public async Task Given_CancelledRun_When_AccountIsProcessing_Then_CancellationIsNotSwallowed()
    {
        var id = Guid.NewGuid();
        SetupDue(id);
        _due.Setup(d => d.TryProcessAsync(id, It.IsAny<DateTime>(), It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        await Should.ThrowAsync<OperationCanceledException>(() => _sut.RunOnceAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Given_StartedService_When_Stopped_Then_RunsAtStartAndStopsCleanly()
    {
        var calls = new TaskCompletionSource();
        _due.Setup(d => d.ListDueAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback(() => calls.TrySetResult())
            .ReturnsAsync([]);

        await _sut.StartAsync(CancellationToken.None);
        await calls.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await _sut.StopAsync(CancellationToken.None);

        _due.Verify(d => d.ListDueAsync(It.IsAny<DateTime>(), 50, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_FailingRun_When_ServiceStarts_Then_ItKeepsRunningUntilStopped()
    {
        var calls = new TaskCompletionSource();
        _due.Setup(d => d.ListDueAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback(() => calls.TrySetResult())
            .ThrowsAsync(new InvalidOperationException("database down"));

        await _sut.StartAsync(CancellationToken.None);
        await calls.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Should.NotThrowAsync(() => _sut.StopAsync(CancellationToken.None));
    }
}
