using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Payment.Infrastructure.Persistence.Repositories;

internal sealed class PaymentRepository(PaymentDbContext context) : IPaymentRepository
{
    private static readonly PaymentStatus[] Open = [PaymentStatus.Initiated, PaymentStatus.Pending];

    private IQueryable<PaymentTransaction> Payments => context.PaymentTransactions.IgnoreQueryFilters();

    public Task<PaymentTransaction?> GetAsync(Guid paymentId, CancellationToken cancellationToken = default) =>
        Payments.FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

    public async Task<IReadOnlyList<PaymentTransaction>> ListByAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken = default) =>
        await Payments.Where(p => p.AppointmentId == appointmentId).ToListAsync(cancellationToken);

    public Task<PaymentKey?> FindKeyAsync(string providerReference, Guid? merchantReference, CancellationToken cancellationToken = default) =>
        Payments.Where(p => p.ProviderReference == providerReference || p.Id == merchantReference && p.ProviderReference == null)
            .Select(p => new PaymentKey(p.Id, p.EstablishmentId, p.AppointmentId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentKey>> ListDueChecksAsync(DateTime now, int take, CancellationToken cancellationToken = default) =>
        await Payments.AsNoTracking().Where(p => Open.Contains(p.Status) && p.NextCheckAt <= now).OrderBy(p => p.NextCheckAt).Take(take)
            .Select(p => new PaymentKey(p.Id, p.EstablishmentId, p.AppointmentId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentKey>> ListByPayerAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await Payments.AsNoTracking()
            .Where(p => (p.PatientId == patientId || p.BookedByPatientId == patientId) && (p.PayerPhoneMasked != null || p.RedirectUrl != null))
            .Select(p => new PaymentKey(p.Id, p.EstablishmentId, p.AppointmentId)).ToListAsync(cancellationToken);

    public Task<int> CountSuccessNotAppliedAsync(DateTime succeededBefore, CancellationToken cancellationToken = default) =>
        Payments.CountAsync(p => p.RefundedAmountXof < p.AmountXof
            && (p.UnappliedAt != null || p.Status == PaymentStatus.Succeeded && p.AppliedAt == null && p.CompletedAt < succeededBefore), cancellationToken);

    public Task<int> CountOpenOlderThanAsync(DateTime limit, CancellationToken cancellationToken = default) =>
        Payments.CountAsync(p => Open.Contains(p.Status) && p.CreatedAt < limit, cancellationToken);

    public async Task<(IReadOnlyList<PaymentTransaction> Items, int Total)> ListAsync(PaymentFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        // Sans patient ni établissement, rien : ces lectures ne s'appuient jamais sur la seule RLS.
        if (filter.PatientIds is null && filter.EstablishmentId is null)
            return ([], 0);

        var query = Payments.AsNoTracking();
        if (filter.PatientIds is { } patients)
            query = query.Where(p => patients.Contains(p.PatientId));
        if (filter.EstablishmentId is { } establishment)
            query = query.Where(p => p.EstablishmentId == establishment);
        if (filter.AppointmentId is { } appointment)
            query = query.Where(p => p.AppointmentId == appointment);
        if (filter.AppointmentCode is { } code)
            query = query.Where(p => p.AppointmentCode == code);
        if (filter.Status is { } status)
            query = query.Where(p => p.Status == status);
        if (filter.From is { } from)
            query = query.Where(p => p.CreatedAt >= from);
        if (filter.To is { } to)
            query = query.Where(p => p.CreatedAt < to);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public void Add(PaymentTransaction payment) => context.PaymentTransactions.Add(payment);
}

internal sealed class RefundRepository(PaymentDbContext context) : IRefundRepository
{
    private IQueryable<Refund> Refunds => context.Refunds.IgnoreQueryFilters();

    public Task<Refund?> GetAsync(Guid refundId, CancellationToken cancellationToken = default) =>
        Refunds.FirstOrDefaultAsync(r => r.Id == refundId, cancellationToken);

    public async Task<IReadOnlyList<Refund>> ListByPaymentsAsync(IReadOnlyCollection<Guid> paymentIds, CancellationToken cancellationToken = default)
    {
        var stored = await Refunds.Where(r => paymentIds.Contains(r.PaymentId)).ToListAsync(cancellationToken);
        // Les remboursements ajoutés dans la transaction en cours comptent déjà dans le reste dû.
        var added = context.ChangeTracker.Entries<Refund>().Where(e => e.State == EntityState.Added && paymentIds.Contains(e.Entity.PaymentId)).Select(e => e.Entity);
        return [.. stored, .. added.Except(stored)];
    }

    public async Task<IReadOnlyList<RefundKey>> ListDueAsync(DateTime now, int take, CancellationToken cancellationToken = default) =>
        await (from refund in Refunds.AsNoTracking()
               join payment in context.PaymentTransactions.IgnoreQueryFilters() on refund.PaymentId equals payment.Id
               where (refund.Status == RefundStatus.Requested || refund.Status == RefundStatus.Pending) && refund.NextAttemptAt <= now
               orderby refund.NextAttemptAt
               select new RefundKey(refund.Id, refund.PaymentId, refund.EstablishmentId, payment.AppointmentId))
            .Take(take).ToListAsync(cancellationToken);

    public void Add(Refund refund) => context.Refunds.Add(refund);
}

internal sealed class PayableAppointmentRepository(PaymentDbContext context) : IPayableAppointmentRepository
{
    private IQueryable<PayableAppointment> Appointments => context.PayableAppointments.IgnoreQueryFilters();

    public Task<PayableAppointment?> GetAsync(Guid appointmentId, CancellationToken cancellationToken = default) =>
        Appointments.FirstOrDefaultAsync(a => a.AppointmentId == appointmentId, cancellationToken);

    public async Task<IReadOnlyList<(Guid AppointmentId, Guid EstablishmentId)>> ListByPatientAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var rows = await Appointments.AsNoTracking().Where(a => a.PatientId == patientId).Select(a => new { a.AppointmentId, a.EstablishmentId }).ToListAsync(cancellationToken);
        return rows.Select(r => (r.AppointmentId, r.EstablishmentId)).ToList();
    }

    public void Add(PayableAppointment appointment) => context.PayableAppointments.Add(appointment);

    public void Remove(PayableAppointment appointment) => context.PayableAppointments.Remove(appointment);
}

internal sealed class GuardianshipDirectory(PaymentDbContext context) : IGuardianshipDirectory
{
    public async Task<IReadOnlyList<Guid>> ListDependentIdsAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        await context.Guardianships.AsNoTracking().Where(g => g.GuardianPatientId == guardianPatientId && g.RemovedAt == null)
            .Select(g => g.DependentPatientId).ToListAsync(cancellationToken);

    public Task RemoveForPatientAsync(Guid patientId, DateTime at, CancellationToken cancellationToken = default) =>
        context.Guardianships.Where(g => (g.GuardianPatientId == patientId || g.DependentPatientId == patientId) && g.RemovedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.RemovedAt, at).SetProperty(g => g.LastEventAt, at), cancellationToken);
}
