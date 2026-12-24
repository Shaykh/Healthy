using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>Tâche périodique des offres de liste d'attente (D12) : une passe par portée de service, reprise après erreur, arrêt propre.</summary>
public sealed class WaitlistOfferHostedServiceTests
{
    private static (ServiceProvider Provider, Mock<IWaitlistOfferGate> Gate) Build(Func<Task<int>> run)
    {
        var gate = new Mock<IWaitlistOfferGate>();
        gate.Setup(g => g.RunAsync(It.IsAny<Func<CancellationToken, Task<int>>>(), It.IsAny<CancellationToken>())).Returns(run);
        var systemAccess = new Mock<IAppointmentSystemAccess>();
        systemAccess.Setup(a => a.Begin(It.IsAny<AppointmentSystemReason>())).Returns(Mock.Of<IDisposable>());
        var services = new ServiceCollection();
        services.AddSingleton(gate.Object);
        services.AddSingleton(Mock.Of<IWaitlistRepository>());
        services.AddSingleton(Mock.Of<IProfessionalWindowsReader>());
        services.AddSingleton(Mock.Of<IWaitlistOfferService>());
        services.AddSingleton(systemAccess.Object);
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ILogger<WaitlistOfferExpiryService>>(NullLogger<WaitlistOfferExpiryService>.Instance);
        services.AddScoped<WaitlistOfferExpiryService>();
        return (services.BuildServiceProvider(), gate);
    }

    [Fact]
    public async Task Given_OnePass_When_RunningOnce_Then_TheExpiryServiceRunsInAFreshScopeAndItsCountIsReturned()
    {
        var (provider, gate) = Build(() => Task.FromResult(3));
        var service = new WaitlistOfferHostedService(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<WaitlistOfferHostedService>.Instance);

        (await service.RunOnceAsync(CancellationToken.None)).ShouldBe(3);

        gate.Verify(g => g.RunAsync(It.IsAny<Func<CancellationToken, Task<int>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_APassThatFails_When_Started_Then_TheFailureIsLoggedAndTheServiceStopsCleanly()
    {
        var ran = new TaskCompletionSource();
        var (provider, _) = Build(() =>
        {
            ran.TrySetResult();
            throw new InvalidOperationException("boom");
        });
        var logger = new Mock<ILogger<WaitlistOfferHostedService>>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        var service = new WaitlistOfferHostedService(provider.GetRequiredService<IServiceScopeFactory>(), logger.Object);

        await service.StartAsync(CancellationToken.None);
        await ran.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Task.Delay(200); // laisse la boucle journaliser l'échec avant l'arrêt
        await service.StopAsync(CancellationToken.None);

        logger.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<InvalidOperationException>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        WaitlistOfferHostedService.Period.ShouldBe(TimeSpan.FromMinutes(1));
    }
}
