using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;

namespace Healthy.Payment.Application.Services;

/// <summary>Calculs de remboursement, toujours appelés sous le verrou du rendez-vous (arbitrage 4).</summary>
public static class RefundPolicy
{
    /// <summary>Reste remboursable : payé moins les remboursements non échoués (un échec libère son montant).</summary>
    public static int Remaining(PaymentTransaction payment, IEnumerable<Refund> refunds) =>
        Math.Max(0, payment.AmountXof - refunds.Where(r => r.PaymentId == payment.Id && r.Status != RefundStatus.Failed).Sum(r => r.AmountXof));

    /// <summary>
    /// Crée le remboursement automatique du reste dû, au plus un par paiement quel que soit son état : l'annulation et le paiement non appliqué du même paiement, dans
    /// un ordre quelconque ou rejoués, n'en produisent qu'un.
    /// </summary>
    public static async Task<Refund?> RequestAutomaticAsync(
        IRefundRepository refunds, PaymentTransaction payment, RefundCause cause, DateTime now, CancellationToken cancellationToken)
    {
        var existing = await refunds.ListByPaymentsAsync([payment.Id], cancellationToken);
        if (existing.Any(r => r.IsAutomatic))
            return null;

        var remaining = Remaining(payment, existing);
        if (remaining == 0)
            return null;

        var refund = Refund.Request(payment, remaining, cause, null, now);
        refunds.Add(refund);
        return refund;
    }
}
