using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>Tâche horaire de recalcul des prochaines disponibilités (D8) : un couple (établissement, praticien) par portée et par contexte, un échec n'arrête pas les suivants.</summary>
public sealed class NextAvailabilityHostedServiceTests
{
    private readonly Guid _clinic = Guid.NewGuid();
    private readonly Guid _cabinet = Guid.NewGuid();
    private readonly Guid _first = Guid.NewGuid();
    private readonly Guid _second = Guid.NewGuid();
    private readonly List<(Guid? Establishment, Guid Professional)> _recomputed = [];
    private readonly Mock<INextAvailabilityGate> _gate = new();
    private readonly Mock<INextAvailabilityRecalculator> _recalculator = new();
    private readonly Mock<IProfessionalWindowsReader> _windows = new();
    private readonly Healthy.Shared.Infrastructure.Establishments.EstablishmentContext _context = new();
    private readonly NextAvailabilityHostedService _sut;

    public NextAvailabilityHostedServiceTests()
    {
        _windows.Setup(w => w.ListProfessionalEstablishmentsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([(_clinic, _first), (_cabinet, _second)]);
        _gate.Setup(g => g.TryRunAsync(It.IsAny<Guid>(), It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Guid, Func<CancellationToken, Task>, CancellationToken>(async (_, work, token) =>
            {
                await work(token);
                return true;
            });
        _recalculator.Setup(r => r.RecomputeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, CancellationToken>((professional, _) => _recomputed.Add((_context.EstablishmentId, professional)))
            .Returns(Task.CompletedTask);

        var services = new ServiceCollection();
        services.AddScoped(_ => _windows.Object);
        services.AddScoped(_ => _gate.Object);
        services.AddScoped(_ => _recalculator.Object);
        services.AddScoped(sp => new NextAvailabilityRefresher(sp.GetRequiredService<INextAvailabilityGate>(), sp.GetRequiredService<INextAvailabilityRecalculator>(), NullLogger<NextAvailabilityRefresher>.Instance));
        var provider = services.BuildServiceProvider();

        _sut = new NextAvailabilityHostedService(provider.GetRequiredService<IServiceScopeFactory>(), _context, TimeProvider.System, NullLogger<NextAvailabilityHostedService>.Instance);
    }

    [Fact]
    public async Task Given_TwoProfessionalsInTwoEstablishments_When_RunningOnce_Then_EachIsRecomputedUnderItsOwnEstablishmentAndContextIsRestored()
    {
        var processed = await _sut.RunOnceAsync(CancellationToken.None);

        processed.ShouldBe(2);
        _recomputed.ShouldBe([(_clinic, _first), (_cabinet, _second)]);
        _context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_AnotherInstanceHoldingAProfessional_When_RunningOnce_Then_ItIsSkippedAndNotCounted()
    {
        _gate.Setup(g => g.TryRunAsync(_first, It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var processed = await _sut.RunOnceAsync(CancellationToken.None);

        processed.ShouldBe(1);
        _recomputed.ShouldBe([(_cabinet, _second)]);
    }

    [Fact]
    public async Task Given_AFailingProfessional_When_RunningOnce_Then_TheNextOneIsStillProcessed()
    {
        _recalculator.Setup(r => r.RecomputeAsync(_first, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        var processed = await _sut.RunOnceAsync(CancellationToken.None);

        processed.ShouldBe(1);
        _recomputed.ShouldBe([(_cabinet, _second)]);
    }

    [Fact]
    public void Given_HourlyPeriod_When_ReadingTheInterval_Then_ItIsOneHour() =>
        NextAvailabilityHostedService.Interval.ShouldBe(TimeSpan.FromHours(1));
}
