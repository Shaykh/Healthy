using Healthy.Shared.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Background service that reads unprocessed outbox messages and publishes them to the message broker.
/// Register in each service that uses the outbox (with the same scope as IOutboxStore and IMessagePublisher).
/// </summary>
public sealed class OutboxProcessorHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxProcessorHostedService> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private const int IntervalSeconds = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox processor iteration failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(IntervalSeconds), stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken stoppingToken)
    {
        using var scope = scopeFactory.CreateScope();
        var store = scope.ServiceProvider.GetService<IOutboxStore>();
        var publisher = scope.ServiceProvider.GetService<IMessagePublisher>();

        if (store == null || publisher == null)
            return;

        var pending = await store.GetPendingAsync(BatchSize, stoppingToken);
        if (pending.Count == 0)
            return;

        foreach (var message in pending)
        {
            try
            {
                await publisher.PublishJsonAsync(message.PayloadJson, message.Exchange, message.RoutingKey, stoppingToken);
                await store.MarkProcessedAsync(message.Id, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to publish outbox message {Id}; will retry.", message.Id);
                await store.MarkFailedAsync(message.Id, ex.Message, stoppingToken);
            }
        }
    }
}
