using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implémentation EF Core de <see cref="IAppointmentRepository"/>. Les lectures patient ignorent le filtre global (qui ne connaît que le patient actif) et s'appuient sur la RLS
/// (patient actif et personnes à sa charge, tous établissements) avec des identifiants explicites ; les lectures d'agenda gardent le filtre global (établissement actif).
/// </summary>
public sealed class AppointmentRepository(AppointmentDbContext context) : IAppointmentRepository
{
    private static readonly AppointmentStatus[] Active = [.. AppointmentStatusRules.Active];

    /// <inheritdoc />
    public async Task AddAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default) =>
        await context.Appointments.AddAsync(appointment, cancellationToken);

    /// <inheritdoc />
    public Task<AppointmentAggregate?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Appointments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<AppointmentAggregate> Items, int TotalCount)> ListForPatientsAsync(
        IReadOnlyCollection<Guid> patientIds, bool upcoming, DateTime now, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.Appointments.IgnoreQueryFilters().Where(a => patientIds.Contains(a.PatientId));
        query = upcoming
            ? query.Where(a => Active.Contains(a.Status) && a.Start > now).OrderBy(a => a.Start)
            : query.Where(a => !Active.Contains(a.Status) || a.Start <= now).OrderByDescending(a => a.Start);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    /// <inheritdoc />
    public Task<int> CountUpcomingActiveAsync(Guid patientId, Guid professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        context.Appointments.IgnoreQueryFilters()
            .CountAsync(a => a.PatientId == patientId && a.ProfessionalId == professionalId && Active.Contains(a.Status) && a.Start > now, cancellationToken);

    /// <inheritdoc />
    public Task<bool> HasActiveOverlapAsync(Guid patientId, DateTime start, DateTime end, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Appointments.IgnoreQueryFilters()
            .AnyAsync(a => a.PatientId == patientId && Active.Contains(a.Status) && a.Id != excludeId && a.Start < end && start < a.End, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AppointmentAggregate>> ListByRangeAsync(IReadOnlyCollection<Guid>? professionalIds, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var query = context.Appointments.Where(a => a.Start < to && from < a.End);
        if (professionalIds is not null)
            query = query.Where(a => professionalIds.Contains(a.ProfessionalId));

        return await query.OrderBy(a => a.Start).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListEstablishmentsOfPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await context.Appointments.IgnoreQueryFilters().Where(a => a.PatientId == patientId).Select(a => a.EstablishmentId).Distinct().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AppointmentAggregate>> ListOfPatientAsync(Guid patientId, Guid establishmentId, CancellationToken cancellationToken = default) =>
        await context.Appointments.IgnoreQueryFilters()
            .Where(a => a.PatientId == patientId && a.EstablishmentId == establishmentId)
            .OrderBy(a => a.Start).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListEstablishmentsWithUpcomingActiveAsync(Guid professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        await context.Appointments.IgnoreQueryFilters()
            .Where(a => a.ProfessionalId == professionalId && Active.Contains(a.Status) && a.Start > now)
            .Select(a => a.EstablishmentId).Distinct().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<(Guid AppointmentId, Guid EstablishmentId)>> ListExpiredHoldsAsync(DateTime now, int batchSize, CancellationToken cancellationToken = default)
    {
        var due = await context.Appointments.IgnoreQueryFilters()
            .Where(a => a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt <= now)
            .OrderBy(a => a.HoldExpiresAt)
            .Take(batchSize)
            .Select(a => new { a.Id, a.EstablishmentId })
            .ToListAsync(cancellationToken);
        return due.Select(a => (a.Id, a.EstablishmentId)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AppointmentAggregate>> ListUpcomingActiveAsync(Guid? professionalId, DateTime now, CancellationToken cancellationToken = default)
    {
        var query = context.Appointments.Where(a => Active.Contains(a.Status) && a.Start > now);
        if (professionalId is { } professional)
            query = query.Where(a => a.ProfessionalId == professional);

        return await query.OrderBy(a => a.Start).ToListAsync(cancellationToken);
    }
}
