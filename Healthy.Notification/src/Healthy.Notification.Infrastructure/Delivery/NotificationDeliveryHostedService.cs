using Healthy.Notification.Application.Appointments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Infrastructure.Delivery;

/// <summary>
/// Tâche périodique des envois échus (rappels et reprises, D11) : <c>SKIP LOCKED</c>, plusieurs instances sans doublon. Désactivable par <c>Notification:Delivery:Enabled=false</c>.
/// </summary>
public sealed class NotificationDeliveryHostedService : BackgroundService
{
    private static readonly TimeSpan DefaultPeriod = TimeSpan.FromSeconds(15);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationDeliveryHostedService> _logger;
    private readonly TimeSpan _period;

    /// <summary>Constructeur de l'injection de dépendances.</summary>
    public NotificationDeliveryHostedService(IServiceScopeFactory scopeFactory, ILogger<NotificationDeliveryHostedService> logger)
        : this(scopeFactory, DefaultPeriod, logger)
    {
    }

    /// <summary>Constructeur à période choisie (tests).</summary>
    public NotificationDeliveryHostedService(IServiceScopeFactory scopeFactory, TimeSpan period, ILogger<NotificationDeliveryHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _period = period;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_period);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<INotificationDelivery>().RunDueAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "The notification delivery task failed; it will run again at the next period.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
