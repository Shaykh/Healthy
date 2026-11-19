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
/// Rows are reserved with a lease (see <see cref="OutboxProcessorOptions.LeaseSeconds"/>) so several instances can run side by side.
/// Configure failure policy via <see cref="OutboxProcessorOptions"/> (e.g. MaxPublishAttempts).
/// </summary>
public sealed class OutboxProcessorHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxProcessorOptions> options,
    ILogger<OutboxProcessorHostedService> logger) : BackgroundService
{
    private readonly OutboxProcessorOptions _options = ValidateOptions(options.Value);
    private readonly string _instanceId = $"{Environment.MachineName}:{Guid.NewGuid():N}";

    private static OutboxProcessorOptions ValidateOptions(OutboxProcessorOptions value)
    {
        if (value.LeaseSeconds <= 0)
            throw new InvalidOperationException("OutboxProcessor:LeaseSeconds must be greater than zero.");
        return value;
    }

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
        var lease = TimeSpan.FromSeconds(_options.LeaseSeconds);
        // Started before the claim: the DB lease starts at claim time, so measuring from here is conservative.
        var leaseClock = Stopwatch.StartNew();
        var pending = await store.ClaimPendingAsync(batchSize, maxAttempts, _instanceId, lease, stoppingToken);
        if (pending.Count == 0)
            return;

        var published = 0;
        foreach (var message in pending)
        {
            // Lease guard: past half the lease, another instance may soon reclaim the remaining rows; stop to avoid duplicates.
            if (leaseClock.Elapsed > lease / 2)
            {
                logger.LogWarning(
                    "Lease guard: batch interrupted after {Published}/{Total} messages ({Elapsed} elapsed of a {Lease} lease); remaining rows will be picked up after the lease expires.",
                    published, pending.Count, leaseClock.Elapsed, lease);
                break;
            }

            try
            {
                // Restore trace context from outbox so the publish continues the original request's trace
                using (TraceContextPropagation.TryParse(message.TraceParent, message.TraceState, out var parentContext)
                    ? TraceContextPropagation.MessagingActivitySource.StartActivity("outbox.publish", ActivityKind.Producer, parentContext)
                    : TraceContextPropagation.MessagingActivitySource.StartActivity("outbox.publish", ActivityKind.Producer))
                {
                    await publisher.PublishJsonAsync(message.PayloadJson, message.Exchange, message.RoutingKey, message.Id.ToString(), stoppingToken);
                }
                await store.MarkProcessedAsync(message.Id, stoppingToken);
                published++;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to publish outbox message {Id}; will retry (see OutboxProcessor:MaxPublishAttempts for failure policy).", message.Id);
                await store.MarkFailedAsync(message.Id, ex.Message, stoppingToken);
            }
        }
    }
}
