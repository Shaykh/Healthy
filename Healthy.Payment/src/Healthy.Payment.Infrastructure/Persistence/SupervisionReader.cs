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
        query = filter.Alert switch
        {
            PaymentAlert.PendingTooLong => query.Where(p => (p.Status == "initiated" || p.Status == "pending") && p.CreatedAt < stale),
            PaymentAlert.RefundFailed => query.Where(p => context.Refunds.Any(r => r.PaymentId == p.Id && r.Status == "failed")),
            PaymentAlert.SuccessNotApplied => query.Where(p => p.UnappliedAt != null
                && !context.Refunds.Any(r => r.PaymentId == p.Id && r.Cause != "manual" && r.Status == "succeeded")),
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
            if (own.Any(r => r.Status == RefundStatus.Failed))
                alerts.Add(PaymentAlert.RefundFailed);
            if (row.UnappliedAt is not null && !own.Any(r => r.Cause != RefundCause.Manual && r.Status == RefundStatus.Succeeded))
                alerts.Add(PaymentAlert.SuccessNotApplied);

            return new SupervisedPayment(
                row.Id, row.AppointmentId, row.AppointmentCode, row.EstablishmentId, row.PatientId, row.AmountXof, Wire.ParseChannel(row.Channel), status,
                row.FailureReason is null ? null : Wire.ParseReason(row.FailureReason), row.PayerPhoneMasked, row.Provider, row.ProviderReference, row.ProviderFeeXof,
                row.PlatformCommissionXof, row.RefundedAmountXof, row.CreatedAt, row.CompletedAt, own, alerts);
        }).ToList();
    }
}
