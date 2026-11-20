using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// EF1002 : les seuls éléments interpolés dans le SQL sont des identifiants (table, colonnes) lus dans le modèle EF et cités par ProcessedMessageTable ;
// les valeurs (MessageId, durées) sont toujours passées en paramètres (REV-02-006).
#pragma warning disable EF1002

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
        var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService<IProcessedMessageStoreDbContext>();
        var t = ProcessedMessageTable.From(dbContext);

        // Horloge de la base (REV-02-006), la même que le claim : une horloge applicative en avance ne purge pas un claim encore valide.
        var deleted = await dbContext.Database.ExecuteSqlRawAsync($"DELETE FROM {t.Table} WHERE {t.ExpiresAtUtc} < now()", cancellationToken);
        if (deleted > 0)
            logger.LogInformation("Purged {Count} expired processed integration messages.", deleted);
        return deleted;
    }
}
