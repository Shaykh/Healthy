using Healthy.Payment.Application.Services;
using Healthy.Payment.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Payment.Infrastructure.Tests;

/// <summary>La tâche périodique survit à un délai HTTP dépassé (<see cref="TaskCanceledException"/>) et ne s'arrête qu'avec l'hôte (REV-17-003).</summary>
public sealed class PaymentMaintenanceHostedServiceTests
{
    private sealed class TimingOutReconciliation : IPaymentReconciliation
    {
        private readonly TaskCompletionSource _secondPass = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _calls;

        public Task SecondPass => _secondPass.Task;

        public Task RunAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) >= 2)
                _secondPass.TrySetResult();
            throw new TaskCanceledException("HTTP timeout");
        }
    }

    private sealed class CountingFollowUp : IRefundFollowUp
    {
        public int Calls { get; private set; }

        public Task RunAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private static PaymentMaintenanceHostedService Service(IPaymentReconciliation reconciliation, IRefundFollowUp followUp)
    {
        var services = new ServiceCollection();
        services.AddSingleton(reconciliation);
        services.AddSingleton(followUp);
        return new PaymentMaintenanceHostedService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), TimeSpan.FromMilliseconds(10), TimeProvider.System,
            NullLogger<PaymentMaintenanceHostedService>.Instance);
    }

    [Fact]
    public async Task Given_ATimeoutInTheReconciliation_When_RunningOnce_Then_TheRefundFollowUpStillRuns()
    {
        var followUp = new CountingFollowUp();

        await Service(new TimingOutReconciliation(), followUp).RunOnceAsync(CancellationToken.None);

        followUp.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ATimeoutInAPass_When_Started_Then_AnotherPassTakesPlace()
    {
        var reconciliation = new TimingOutReconciliation();
        using var service = Service(reconciliation, new CountingFollowUp());

        await service.StartAsync(CancellationToken.None);
        try
        {
            await reconciliation.SecondPass.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }
}
