using Healthy.Payment.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Payment.Infrastructure.Persistence;

/// <summary>Rattrapage et suivi des remboursements, à intervalle régulier (<c>Payment:Maintenance</c>). Deux instances ne doublent rien : tout est relu sous verrou.</summary>
public sealed class PaymentMaintenanceHostedService(
    IServiceScopeFactory scopes, TimeSpan interval, TimeProvider clock, ILogger<PaymentMaintenanceHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Arrêt de l'hôte.
        }
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using (var scope = scopes.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<IPaymentReconciliation>().RunAsync(cancellationToken);
            await using (var scope = scopes.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<IRefundFollowUp>().RunAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The payment maintenance run failed; it will run again.");
        }
    }
}
