using System.Diagnostics;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Service d'arrière-plan qui lit les messages d'outbox non traités et les publie vers le courtier de messages.
/// Il s'appuie sur l'outbox transactionnelle : la publication n'est jamais dans le même chemin que le commit en base ; si elle échoue, l'événement reste en attente d'un nouvel essai.
/// Les lignes sont réservées par un bail (voir <see cref="OutboxProcessorOptions.LeaseSeconds"/>) afin que plusieurs instances cohabitent.
/// La garde de bail borne le lot <b>et</b> chaque publication à la moitié du bail ; une publication interrompue n'est pas comptée en échec (la ligne est reprise à l'expiration du bail).
/// La politique d'échec se règle par <see cref="OutboxProcessorOptions"/> (par exemple <c>MaxPublishAttempts</c>).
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

    /// <summary>Boucle du processeur : réserve et publie un lot, consigne toute erreur sans arrêter la boucle, puis attend <c>IntervalSeconds</c> avant l'itération suivante.</summary>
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

    /// <summary>
    /// Démarre l'activité <c>outbox.publish</c> dans le contexte de trace stocké sur la ligne d'outbox. Sans listener enregistré sur la source,
    /// <c>StartActivity</c> renvoie <c>null</c> et le contexte serait perdu : on démarre alors une activité locale, filiale du contexte
    /// stocké, pour que <c>Activity.Current</c> porte le <c>trace-id</c> d'origine jusqu'à l'en-tête <c>traceparent</c> du message (défaut 1.7).
    /// </summary>
    private static Activity? StartPublishActivity(OutboxMessageRecord message)
    {
        var hasParent = TraceContextPropagation.TryParse(message.TraceParent, message.TraceState, out var parentContext);
        var activity = hasParent
            ? TraceContextPropagation.MessagingActivitySource.StartActivity("outbox.publish", ActivityKind.Producer, parentContext)
            : TraceContextPropagation.MessagingActivitySource.StartActivity("outbox.publish", ActivityKind.Producer);
        if (activity is not null || !hasParent)
            return activity;

        var fallback = new Activity("outbox.publish");
        fallback.SetParentId(parentContext.TraceId, parentContext.SpanId, parentContext.TraceFlags);
        if (!string.IsNullOrEmpty(parentContext.TraceState))
            fallback.TraceStateString = parentContext.TraceState;
        return fallback.Start();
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
            // Garde de bail : passé la moitié du bail, une autre instance peut bientôt reprendre les lignes restantes ; on s'arrête pour éviter les doublons.
            var remaining = lease / 2 - leaseClock.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                logger.LogWarning(
                    "Lease guard: batch interrupted after {Published}/{Total} messages ({Elapsed} elapsed of a {Lease} lease); remaining rows will be picked up after the lease expires.",
                    published, pending.Count, leaseClock.Elapsed, lease);
                break;
            }

            // La durée d'une publication est elle aussi bornée à la mi-bail (retries Polly, reconnexion, attente de confirmation comprises).
            using var publishTimeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            publishTimeout.CancelAfter(remaining);
            try
            {
                // Restore trace context from outbox so the publish continues the original request's trace
                using (StartPublishActivity(message))
                {
                    await publisher.PublishJsonAsync(message.PayloadJson, message.Exchange, message.RoutingKey, message.Id.ToString(), publishTimeout.Token);
                }
                await store.MarkProcessedAsync(message.Id, _instanceId, stoppingToken);
                published++;
            }
            catch (Exception) when (publishTimeout.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
            {
                // Publication interrompue par la garde de bail : ni échec comptabilisé ni MarkFailed. La ligne sera reprise à l'expiration du bail.
                logger.LogWarning(
                    "Lease guard: publication of outbox message {Id} exceeded the remaining half lease ({Remaining}); batch interrupted, the row will be picked up after the lease expires.",
                    message.Id, remaining);
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to publish outbox message {Id}; will retry (see OutboxProcessor:MaxPublishAttempts for failure policy).", message.Id);
                await store.MarkFailedAsync(message.Id, _instanceId, ex.Message, stoppingToken);
            }
        }
    }
}
