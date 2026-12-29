using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Payment.Infrastructure.Persistence;

internal sealed class SupervisionReader(PaymentSystemDbContext context) : ISupervisionReader
{
    public async Task<(IReadOnlyList<SupervisedPayment> Items, int Total)> ListAsync(
        SupervisionFilter filter, DateTime now, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.Payments.AsNoTracking();
        if (filter.Status is { } status)
        {
            var wire = status.ToWire();
            query = query.Where(p => p.Status == wire);
        }

        if (filter.OlderThanMinutes is { } minutes)
        {
            var limit = now.AddMinutes(-minutes);
            query = query.Where(p => p.CreatedAt < limit);
        }

        if (filter.EstablishmentId is { } establishment)
            query = query.Where(p => p.EstablishmentId == establishment);
        if (filter.From is { } from)
            query = query.Where(p => p.CreatedAt >= from);
        if (filter.To is { } to)
            query = query.Where(p => p.CreatedAt < to);

        var stale = now - RetrySchedule.StaleAfter;
        var staleRefund = now - RetrySchedule.RefundStaleAfter;
        var notAppliedBefore = now - RetrySchedule.SuccessNotAppliedAfter;
        query = filter.Alert switch
        {
            PaymentAlert.PendingTooLong => query.Where(p => (p.Status == "initiated" || p.Status == "pending") && p.CreatedAt < stale),
            // Même règle que IsUnresolved : un échec est soldé quand tout est remboursé, ou par des remboursements demandés après lui et aboutis.
            PaymentAlert.RefundFailed => query.Where(p => p.RefundedAmountXof < p.AmountXof && context.Refunds.Any(f => f.PaymentId == p.Id && f.Status == "failed"
                && (context.Refunds.Where(s => s.PaymentId == p.Id && s.Status == "succeeded" && s.CreatedAt >= f.CompletedAt).Sum(s => (int?)s.AmountXof) ?? 0) < f.AmountXof)),
            PaymentAlert.RefundPendingTooLong => query.Where(p => context.Refunds.Any(r => r.PaymentId == p.Id
                && (r.Status == "requested" || r.Status == "pending") && r.CreatedAt <= staleRefund)),
            PaymentAlert.SuccessNotApplied => query.Where(p => p.RefundedAmountXof < p.AmountXof
                && (p.UnappliedAt != null || p.Status == "succeeded" && p.AppliedAt == null && p.CompletedAt < notAppliedBefore)),
            _ => query
        };

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (await MapAsync(rows, now, cancellationToken), total);
    }

    public async Task<SupervisedPayment?> GetAsync(Guid paymentId, DateTime now, CancellationToken cancellationToken = default)
    {
        var rows = await context.Payments.AsNoTracking().Where(p => p.Id == paymentId).ToListAsync(cancellationToken);
        return (await MapAsync(rows, now, cancellationToken)).SingleOrDefault();
    }

    public async Task<IReadOnlyList<SupervisedTransition>> ListTransitionsAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var rows = await context.Events.AsNoTracking().Where(e => e.PaymentId == paymentId).OrderBy(e => e.OccurredAt).ToListAsync(cancellationToken);
        // À instant égal (initiation suivie d'un refus immédiat), l'ordre du cycle de vie départage.
        return rows
            .OrderBy(e => e.OccurredAt).ThenBy(e => (int)Wire.ParseStatus(e.ToStatus))
            .Select(e => new SupervisedTransition(
                Wire.ParseKind(e.Kind), e.FromStatus is null ? null : Wire.ParseStatus(e.FromStatus), Wire.ParseStatus(e.ToStatus), Wire.ParseSource(e.Source), e.OccurredAt))
            .ToList();
    }

    /// <summary>Un remboursement en échec reste dû tant que les remboursements demandés après son échec et aboutis ne couvrent pas son montant.</summary>
    private static bool IsUnresolved(SupervisedRefund failed, IEnumerable<SupervisedRefund> refunds) =>
        refunds.Where(r => r.Status == RefundStatus.Succeeded && r.CreatedAt >= failed.CompletedAt).Sum(r => r.AmountXof) < failed.AmountXof;

    private async Task<IReadOnlyList<SupervisedPayment>> MapAsync(IReadOnlyList<PlatformPaymentRow> rows, DateTime now, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.Id).ToList();
        var refunds = await context.Refunds.AsNoTracking().Where(r => ids.Contains(r.PaymentId)).OrderBy(r => r.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(row =>
        {
            var own = refunds.Where(r => r.PaymentId == row.Id)
                .Select(r => new SupervisedRefund(r.Id, r.PaymentId, r.AmountXof, Wire.ParseRefundStatus(r.Status), Wire.ParseCause(r.Cause), r.CreatedAt, r.CompletedAt))
                .ToList();
            var status = Wire.ParseStatus(row.Status);
            var alerts = new List<PaymentAlert>();
            if (status is PaymentStatus.Initiated or PaymentStatus.Pending && row.CreatedAt < now - RetrySchedule.StaleAfter)
                alerts.Add(PaymentAlert.PendingTooLong);
            var owed = row.RefundedAmountXof < row.AmountXof;
            if (owed && own.Any(f => f.Status == RefundStatus.Failed && IsUnresolved(f, own)))
                alerts.Add(PaymentAlert.RefundFailed);
            var neverApplied = status == PaymentStatus.Succeeded && row.AppliedAt is null && row.CompletedAt < now - RetrySchedule.SuccessNotAppliedAfter;
            if (owed && (row.UnappliedAt is not null || neverApplied))
                alerts.Add(PaymentAlert.SuccessNotApplied);
            if (own.Any(r => r.Status is RefundStatus.Requested or RefundStatus.Pending && r.CreatedAt <= now - RetrySchedule.RefundStaleAfter))
                alerts.Add(PaymentAlert.RefundPendingTooLong);

            return new SupervisedPayment(
                row.Id, row.AppointmentId, row.AppointmentCode, row.EstablishmentId, row.PatientId, row.AmountXof, Wire.ParseChannel(row.Channel), status,
                row.FailureReason is null ? null : Wire.ParseReason(row.FailureReason), row.PayerPhoneMasked, row.Provider, row.ProviderReference, row.ProviderFeeXof,
                row.PlatformCommissionXof, row.RefundedAmountXof, row.CreatedAt, row.CompletedAt, own, alerts);
        }).ToList();
    }
}
