using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Service d'arrière-plan qui supprime périodiquement les lignes expirées de <c>ProcessedIntegrationMessages</c> (D4, défaut 7.4).
/// L'intervalle vient de <see cref="ProcessedMessageOptions.PurgeIntervalMinutes"/> (60 min par défaut). Enregistré par
/// <see cref="IntegrationEventConsumerServiceCollectionExtensions.AddIntegrationEventConsumer"/> avec le magasin durable.
/// </summary>
public sealed class ProcessedMessagePurgeHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<ProcessedMessageOptions> options,
    ILogger<ProcessedMessagePurgeHostedService> logger) : BackgroundService
{
    private readonly ProcessedMessageOptions _options = options.Value.Validate();

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PurgeExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Purge of expired processed integration messages failed.");
            }

            try
            {
                await Task.Delay(_options.PurgeInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Supprime les lignes dont <c>ExpiresAtUtc</c> est dépassée et renvoie leur nombre.</summary>
    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var now = DateTime.UtcNow;
        var deleted = await ctx.ProcessedIntegrationMessages
            .Where(e => e.ExpiresAtUtc < now)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
            logger.LogInformation("Purged {Count} expired processed integration messages.", deleted);
        return deleted;
    }
}
