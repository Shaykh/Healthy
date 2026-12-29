using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Logging;

namespace Healthy.Payment.Application.Services;

public interface IRefundFollowUp
{
    Task RunAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Suivi des remboursements (D11) : envoi à l'agrégateur, vérification, trois essais puis <c>failed</c> ; <c>payment.refunded</c> à l'aboutissement seulement. La référence
/// marchande rend un envoi rejoué sans effet chez l'agrégateur ; l'état est relu sous verrou avant toute écriture.
/// </summary>
public sealed class RefundFollowUp(
    IPaymentRepository payments,
    IRefundRepository refunds,
    IPaymentProvider provider,
    IPaymentTransactionRunner runner,
    IPaymentSystemAccess systemAccess,
    IEstablishmentContextAccessor context,
    IOutboxWriter outbox,
    PaymentMetrics metrics,
    TimeProvider clock,
    ILogger<RefundFollowUp> logger) : IRefundFollowUp
{
    public static readonly TimeSpan CheckDelay = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

    private const int BatchSize = 100;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RefundKey> due;
        using (systemAccess.Begin(PaymentSystemReason.RefundFollowUp))
            due = await refunds.ListDueAsync(clock.GetUtcNow().UtcDateTime, BatchSize, cancellationToken);

        foreach (var key in due)
        {
            try
            {
                await ProcessAsync(key, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Follow-up of refund {RefundId} failed; it will be retried.", key.RefundId);
            }
        }
    }

    private async Task ProcessAsync(RefundKey key, CancellationToken cancellationToken)
    {
        using var scope = context.Use(key.EstablishmentId);

        var refund = await refunds.GetAsync(key.RefundId, cancellationToken);
        var payment = await payments.GetAsync(key.PaymentId, cancellationToken);
        if (refund is null || payment?.ProviderReference is not { } paymentReference || !refund.IsOpen)
            return;

        var expected = (refund.Status, refund.Attempts);
        ProviderRefundSubmission? submission = null;
        ProviderState? state = null;
        try
        {
            if (refund.Status == RefundStatus.Requested)
                submission = await provider.RefundAsync(
                    new ProviderRefundRequest(refund.MerchantReference, paymentReference, refund.AmountXof, refund.CreatedAt), cancellationToken);
            else
                state = await provider.GetRefundStatusAsync(refund.ProviderReference!, cancellationToken);
        }
        catch (ProviderUnavailableException ex)
        {
            // Pas un échec : l'essai n'est pas compté.
            logger.LogWarning(ex, "The payment provider is unavailable; refund {RefundId} will be retried.", refund.Id);
        }

        await runner.RunAsync(key.AppointmentId, async ct =>
        {
            var current = await refunds.GetAsync(key.RefundId, ct);
            var tracked = await payments.GetAsync(key.PaymentId, ct);
            if (current is null || tracked is null || (current.Status, current.Attempts) != expected)
                return false;

            var now = clock.GetUtcNow().UtcDateTime;
            if (submission is { Accepted: true, RefundReference: { } reference })
                current.Submitted(reference, now + CheckDelay);
            else if (submission is { Accepted: false } || state == ProviderState.Failed)
                Fail(current, now);
            else if (state == ProviderState.Succeeded)
                await CompleteAsync(tracked, current, now, ct);
            else
                current.Postpone(now + (current.Status == RefundStatus.Requested ? RetryDelay : CheckDelay));
            return true;
        }, cancellationToken);
    }

    private void Fail(Refund refund, DateTime now)
    {
        refund.AttemptFailed(now, now + RetryDelay);
        if (refund.Status != RefundStatus.Failed)
            return;
        metrics.RefundFailed.Add(1);
        logger.LogWarning("Refund {RefundId} failed after {Attempts} attempts.", refund.Id, refund.Attempts);
    }

    private async Task CompleteAsync(PaymentTransaction payment, Refund refund, DateTime now, CancellationToken cancellationToken)
    {
        refund.Succeed(now);
        payment.ApplyRefund(refund.AmountXof, refund.IsAutomatic ? TransitionSource.Event : TransitionSource.BackOffice, now);
        metrics.Refunded.Add(1);
        await outbox.EnqueueAsync("payment.refunded", new PaymentRefundedIntegrationEvent
        {
            PaymentId = payment.Id,
            RefundId = refund.Id,
            AppointmentId = payment.AppointmentId,
            Code = payment.AppointmentCode,
            PatientId = payment.PatientId,
            BookedByPatientId = payment.BookedByPatientId,
            AmountXof = refund.AmountXof,
            Cause = refund.Cause.ToWire()
        }, cancellationToken);
    }
}
