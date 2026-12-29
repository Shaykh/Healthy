using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>Tâche périodique d'expiration des retenues (itération 17, D4) : une passe par portée de service, reprise après erreur, arrêt propre.</summary>
public sealed class PaymentHoldExpiryHostedServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static ServiceProvider Build(Mock<IAppointmentRepository> appointments, IPaymentHoldGate gate)
    {
        var systemAccess = new Mock<IAppointmentSystemAccess>();
        systemAccess.Setup(a => a.Begin(It.IsAny<AppointmentSystemReason>())).Returns(Mock.Of<IDisposable>());
        var services = new ServiceCollection();
        services.AddSingleton(gate);
        services.AddSingleton(appointments.Object);
        services.AddSingleton(Mock.Of<IAgendaRepository>());
        services.AddSingleton(Mock.Of<IWaitlistOfferService>());
        services.AddSingleton(systemAccess.Object);
        services.AddSingleton(Mock.Of<IEstablishmentContextAccessor>());
        services.AddSingleton(Mock.Of<IDomainEventDispatcher>());
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddSingleton(Mock.Of<INextAvailabilityRecalculator>());
        services.AddSingleton<TimeProvider>(new FixedClock());
        services.AddSingleton<ILogger<PaymentHoldExpiryService>>(NullLogger<PaymentHoldExpiryService>.Instance);
        services.AddScoped<PaymentHoldExpiryService>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Given_OneExpiredHold_When_RunningOnce_Then_TheCountOfExpiredHoldsIsReturned()
    {
        var appointments = new Mock<IAppointmentRepository>();
        appointments.Setup(a => a.ListExpiredHoldsAsync(Now.UtcDateTime, PaymentHoldExpiryService.BatchSize, It.IsAny<CancellationToken>()))
            .ReturnsAsync([(Guid.NewGuid(), Guid.NewGuid())]);
        var gate = new Mock<IPaymentHoldGate>();
        gate.Setup(g => g.RunAsync(It.IsAny<Func<CancellationToken, Task<Guid?>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(Guid.NewGuid());
        var service = new PaymentHoldExpiryHostedService(Build(appointments, gate.Object).GetRequiredService<IServiceScopeFactory>(), NullLogger<PaymentHoldExpiryHostedService>.Instance);

        (await service.RunOnceAsync(CancellationToken.None)).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ATimeoutOnOneHold_When_RunningOnce_Then_TheNextOnesAreStillExpired()
    {
        var appointments = new Mock<IAppointmentRepository>();
        appointments.Setup(a => a.ListExpiredHoldsAsync(Now.UtcDateTime, PaymentHoldExpiryService.BatchSize, It.IsAny<CancellationToken>()))
            .ReturnsAsync([(Guid.NewGuid(), Guid.NewGuid()), (Guid.NewGuid(), Guid.NewGuid())]);
        var gate = new Mock<IPaymentHoldGate>();
        gate.SetupSequence(g => g.RunAsync(It.IsAny<Func<CancellationToken, Task<Guid?>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HTTP timeout"))
            .ReturnsAsync(Guid.NewGuid());
        var service = new PaymentHoldExpiryHostedService(Build(appointments, gate.Object).GetRequiredService<IServiceScopeFactory>(), NullLogger<PaymentHoldExpiryHostedService>.Instance);

        (await service.RunOnceAsync(CancellationToken.None)).ShouldBe(1);
    }

    [Fact]
    public async Task Given_APassCancelledWithoutHostShutdown_When_Started_Then_TheFailureIsLoggedAndTheServiceKeepsRunning()
    {
        var appointments = new Mock<IAppointmentRepository>();
        appointments.Setup(a => a.ListExpiredHoldsAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HTTP timeout"));
        var logged = new TaskCompletionSource();
        var logger = new Mock<ILogger<PaymentHoldExpiryHostedService>>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        logger.Setup(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<TaskCanceledException>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
            .Callback(() => logged.TrySetResult());
        var service = new PaymentHoldExpiryHostedService(Build(appointments, Mock.Of<IPaymentHoldGate>()).GetRequiredService<IServiceScopeFactory>(), logger.Object);

        await service.StartAsync(CancellationToken.None);
        await logged.Task.WaitAsync(TimeSpan.FromSeconds(10));
        service.ExecuteTask!.IsCompleted.ShouldBeFalse();
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Given_APassThatFails_When_Started_Then_TheFailureIsLoggedAndTheServiceStopsCleanly()
    {
        var appointments = new Mock<IAppointmentRepository>();
        appointments.Setup(a => a.ListExpiredHoldsAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        var logged = new TaskCompletionSource();
        var logger = new Mock<ILogger<PaymentHoldExpiryHostedService>>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        logger.Setup(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<InvalidOperationException>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
            .Callback(() => logged.TrySetResult());
        var service = new PaymentHoldExpiryHostedService(Build(appointments, Mock.Of<IPaymentHoldGate>()).GetRequiredService<IServiceScopeFactory>(), logger.Object);

        await service.StartAsync(CancellationToken.None);
        await logged.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await service.StopAsync(CancellationToken.None);

        PaymentHoldExpiryHostedService.Period.ShouldBe(TimeSpan.FromMinutes(1));
    }
}
