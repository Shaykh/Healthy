using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Payment.Application.Services;

public interface IPaymentReconciliation
{
    Task RunAsync(CancellationToken cancellationToken = default);
}

/// <summary>Rattrapage (D7, RG-070) : vérifie les transactions ouvertes à échéance et met à jour les jauges des transactions anciennes et des succès non appliqués.</summary>
public sealed class PaymentReconciliation(
    IPaymentRepository payments,
    IPaymentSettlement settlement,
    IPaymentSystemAccess systemAccess,
    PaymentMetrics metrics,
    TimeProvider clock,
    ILogger<PaymentReconciliation> logger) : IPaymentReconciliation
{
    private const int BatchSize = 100;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        IReadOnlyList<PaymentKey> due;
        using (systemAccess.Begin(PaymentSystemReason.Reconciliation))
        {
            due = await payments.ListDueChecksAsync(now, BatchSize, cancellationToken);
            metrics.SetStalePending(await payments.CountOpenOlderThanAsync(now - RetrySchedule.StaleAfter, cancellationToken));
            metrics.SetSuccessNotApplied(await payments.CountSuccessNotAppliedAsync(now - RetrySchedule.SuccessNotAppliedAfter, cancellationToken));
        }

        foreach (var key in due)
        {
            try
            {
                await settlement.CheckAsync(key, TransitionSource.Polling, null, cancellationToken: cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Reconciliation of payment {PaymentId} failed; it will be retried.", key.PaymentId);
            }
        }
    }
}
