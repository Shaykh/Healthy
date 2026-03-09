using System.Diagnostics;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Background service that reads unprocessed outbox messages and publishes them to the message broker.
/// Uses the transactional outbox so publishing is never in the same path as the DB commit; if publish fails, the event stays for retry.
/// Configure failure policy via <see cref="OutboxProcessorOptions"/> (e.g. MaxPublishAttempts).
/// </summary>
public sealed class OutboxProcessorHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxProcessorOptions> options,
    ILogger<OutboxProcessorHostedService> logger) : BackgroundService
{
    private readonly OutboxProcessorOptions _options = options.Value;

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

            await Task.Delay(TimeSpan.FromSeconds(_options.IntervalSeconds), stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken stoppingToken)
    {
        using var scope = scopeFactory.CreateScope();
        var store = scope.ServiceProvider.GetService<IOutboxStore>();
        var publisher = scope.ServiceProvider.GetService<IMessagePublisher>();

        if (store == null || publisher == null)
            return;

        var maxAttempts = _options.MaxPublishAttempts > 0 ? _options.MaxPublishAttempts : (int?)null;
        var batchSize = Math.Clamp(_options.BatchSize, 1, OutboxProcessorOptions.MaxBatchSize);
        var pending = await store.GetPendingAsync(batchSize, maxAttempts, stoppingToken);
        if (pending.Count == 0)
            return;

        foreach (var message in pending)
        {
            try
            {
                // Restore trace context from outbox so the publish continues the original request's trace
                using (TraceContextPropagation.TryParse(message.TraceParent, message.TraceState, out var parentContext)
                    ? TraceContextPropagation.MessagingActivitySource.StartActivity("outbox.publish", ActivityKind.Producer, parentContext)
                    : TraceContextPropagation.MessagingActivitySource.StartActivity("outbox.publish", ActivityKind.Producer))
                {
                    await publisher.PublishJsonAsync(message.PayloadJson, message.Exchange, message.RoutingKey, stoppingToken);
                }
                await store.MarkProcessedAsync(message.Id, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to publish outbox message {Id}; will retry (see OutboxProcessor:MaxPublishAttempts for failure policy).", message.Id);
                await store.MarkFailedAsync(message.Id, ex.Message, stoppingToken);
            }
        }
    }
}
