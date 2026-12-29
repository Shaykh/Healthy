using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Logging;

namespace Healthy.Payment.Application.Services;

public interface IPaymentSettlement
{
    /// <summary>Vérifie une transaction auprès de l'agrégateur (hors transaction de base) et applique le résultat sous verrou.</summary>
    /// <param name="notifiedReference">Référence d'agrégateur d'une notification signée, utilisée seulement quand la transaction n'en a pas.</param>
    Task CheckAsync(
        PaymentKey key, TransitionSource source, string? notificationHash, string? notifiedReference = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Seul endroit où un paiement devient réussi ou échoué après coup (RG-061, D7) : notification et rattrapage passent ici, et la relecture sous verrou rend le second
/// passage sans effet. Un montant ou une référence qui ne correspond pas ne confirme jamais.
/// </summary>
public sealed class PaymentSettlement(
    IPaymentRepository payments,
    IRefundRepository refunds,
    IPayableAppointmentRepository appointments,
    IPaymentProvider provider,
    IPaymentTransactionRunner runner,
    IEstablishmentContextAccessor context,
    IOutboxWriter outbox,
    PaymentMetrics metrics,
    TimeProvider clock,
    ILogger<PaymentSettlement> logger) : IPaymentSettlement
{
    public async Task CheckAsync(
        PaymentKey key, TransitionSource source, string? notificationHash, string? notifiedReference = null, CancellationToken cancellationToken = default)
    {
        using var scope = context.Use(key.EstablishmentId);

        var snapshot = await payments.GetAsync(key.PaymentId, cancellationToken);
        if (snapshot is null || snapshot.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded || snapshot.Status == PaymentStatus.Failed && snapshot.UnappliedAt is not null)
            return;

        var usesNotifiedReference = snapshot.ProviderReference is null && notifiedReference is not null;
        ProviderPaymentStatus status;
        try
        {
            status = await provider.GetStatusAsync(
                new ProviderPaymentLookup(snapshot.Id, snapshot.ProviderReference ?? notifiedReference), cancellationToken);
            // Une référence reçue d'une notification n'est ni rattachée ni prise pour un échec sans la référence marchande de cette transaction.
            if (usesNotifiedReference && status.State is ProviderState.Pending or ProviderState.Failed && status.MerchantReference != snapshot.Id)
                status = new ProviderPaymentStatus(ProviderState.Pending);
        }
        catch (ProviderUnavailableException ex)
        {
            logger.LogWarning(ex, "The payment provider is unavailable; payment {PaymentId} will be checked again.", snapshot.Id);
            status = new ProviderPaymentStatus(ProviderState.Pending);
        }

        await runner.RunAsync(key.AppointmentId, async ct =>
        {
            var payment = await payments.GetAsync(key.PaymentId, ct);
            if (payment is not null)
                await ApplyAsync(payment, status, source, notificationHash, ct);
            return true;
        }, cancellationToken);
    }

    private async Task ApplyAsync(PaymentTransaction payment, ProviderPaymentStatus status, TransitionSource source, string? hash, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        switch (status.State)
        {
            case ProviderState.Succeeded:
                if (!Matches(payment, status))
                {
                    logger.LogWarning("The provider answer does not match payment {PaymentId}; it is not confirmed.", payment.Id);
                    metrics.VerificationMismatch.Add(1);
                    payment.ScheduleNextCheck(now);
                    return;
                }

                await SucceedAsync(payment, status.ProviderReference ?? payment.ProviderReference!, source, hash, now, cancellationToken);
                return;

            case ProviderState.Failed when payment.IsOpen:
                await FailAsync(payment, status.Reason ?? PaymentFailureReason.Declined, source, hash, now, cancellationToken);
                return;

            case ProviderState.Unknown when payment.IsOpen && now - payment.CreatedAt >= RetrySchedule.UnknownReferenceGrace:
                await FailAsync(payment, PaymentFailureReason.ProviderError, source, hash, now, cancellationToken);
                return;

            default:
                if (status.State == ProviderState.Pending && payment.Status == PaymentStatus.Initiated && status.ProviderReference is { } reference)
                    payment.Accept(reference, null, source, now, hash);
                payment.ScheduleNextCheck(now);
                return;
        }
    }

    private static bool Matches(PaymentTransaction payment, ProviderPaymentStatus status) =>
        status.AmountXof == payment.AmountXof
        && status.MerchantReference == payment.Id
        && (payment.ProviderReference is null || status.ProviderReference is null || status.ProviderReference == payment.ProviderReference)
        && (payment.ProviderReference is not null || status.ProviderReference is not null);

    private async Task SucceedAsync(
        PaymentTransaction payment, string reference, TransitionSource source, string? hash, DateTime now, CancellationToken cancellationToken)
    {
        if (payment.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded)
            return;

        var others = await payments.ListByAppointmentAsync(payment.AppointmentId, cancellationToken);
        var alreadyPaid = others.Any(p => p.Id != payment.Id && p.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded);
        if (payment.IsOpen && alreadyPaid)
        {
            // Défensif : la base n'admet qu'une réussie par rendez-vous (D8) ; ce second encaissement est traité comme un succès tardif.
            payment.Fail(PaymentFailureReason.ProviderError, source, now, hash);
        }

        if (payment.Status == PaymentStatus.Failed)
        {
            if (payment.UnappliedAt is not null)
                return;
            // A1 : le statut reste failed, le succès est journalisé et remboursé intégralement ; payment.succeeded n'est pas publié.
            payment.RecordLateSuccess(reference, source, now, hash);
            await RefundPolicy.RequestAutomaticAsync(refunds, payment, RefundCause.UnappliedPayment, now, cancellationToken);
            metrics.LateSuccess.Add(1);
            return;
        }

        payment.Succeed(reference, source, now, hash);
        metrics.Succeeded.Add(1);

        var appointment = await appointments.GetAsync(payment.AppointmentId, cancellationToken);
        if (appointment is { IsCancelled: true })
        {
            payment.MarkUnapplied(now);
            await RefundPolicy.RequestAutomaticAsync(refunds, payment, RefundCause.UnappliedPayment, now, cancellationToken);
        }

        await outbox.EnqueueAsync("payment.succeeded", new PaymentSucceededIntegrationEvent
        {
            PaymentId = payment.Id,
            AppointmentId = payment.AppointmentId,
            PatientId = payment.PatientId,
            BookedByPatientId = payment.BookedByPatientId,
            AmountXof = payment.AmountXof,
            Channel = payment.Channel.ToWire(),
            ProviderReference = reference,
            SucceededAt = now
        }, cancellationToken);
    }

    private async Task FailAsync(
        PaymentTransaction payment, PaymentFailureReason reason, TransitionSource source, string? hash, DateTime now, CancellationToken cancellationToken)
    {
        payment.Fail(reason, source, now, hash);
        metrics.Failed.Add(1);
        await outbox.EnqueueAsync("payment.failed", FailedEvent(payment), cancellationToken);
    }

    public static PaymentFailedIntegrationEvent FailedEvent(PaymentTransaction payment) => new()
    {
        PaymentId = payment.Id,
        AppointmentId = payment.AppointmentId,
        Code = payment.AppointmentCode,
        PatientId = payment.PatientId,
        BookedByPatientId = payment.BookedByPatientId,
        ReasonCode = (payment.FailureReason ?? PaymentFailureReason.ProviderError).ToWire()
    };
}
