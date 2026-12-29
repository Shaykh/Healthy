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
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Arrêt de l'hôte.
        }
    }

    /// <summary>Une passe : les deux traitements sont isolés, l'échec de l'un (délai HTTP dépassé compris) n'empêche pas l'autre ; seul l'arrêt de l'hôte interrompt.</summary>
    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IPaymentReconciliation>().RunAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "The payment reconciliation run failed; it will run again.");
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IRefundFollowUp>().RunAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "The refund follow-up run failed; it will run again.");
        }
    }
}
