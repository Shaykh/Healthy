using Healthy.Appointment.Application.Booking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Tâche d'expiration des retenues de paiement (D4) : toutes les minutes, <see cref="PaymentHoldExpiryService"/> traite les retenues échues (<c>SKIP LOCKED</c>, plusieurs instances sans doublon).
/// Désactivable par <c>Booking:PaymentExpiry:Enabled=false</c>.
/// </summary>
public sealed class PaymentHoldExpiryHostedService(IServiceScopeFactory scopeFactory, ILogger<PaymentHoldExpiryHostedService> logger) : BackgroundService
{
    /// <summary>Période entre deux passes.</summary>
    public static readonly TimeSpan Period = TimeSpan.FromMinutes(1);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Period);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "The payment hold expiry task failed; it will run again at the next period.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Exécute une passe dans une portée de service neuve.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PaymentHoldExpiryService>().RunOnceAsync(cancellationToken);
    }
}
