using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Lecteur des vues système <c>professional_availability_windows</c> et <c>professional_occupied_periods</c> (D5), par <see cref="AppointmentSystemDbContext"/> : seule lecture d'Appointment hors de la RLS.</summary>
internal sealed class ProfessionalWindowsReader(AppointmentSystemDbContext context) : IProfessionalWindowsReader
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<AvailabilityWindow>> ListAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        var rows = await context.ProfessionalAvailabilityWindows.AsNoTracking().Where(w => w.ProfessionalId == professionalId).ToListAsync(cancellationToken);
        return rows.Select(w => new AvailabilityWindow(w.ProfessionalId, w.EstablishmentId, w.Weekday, w.StartTime, w.EndTime, w.ValidFrom, w.ValidTo)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(DateTime Start, DateTime End)>> ListOccupiedPeriodsAsync(Guid professionalId, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var rows = await context.ProfessionalOccupiedPeriods.AsNoTracking().Where(p => p.ProfessionalId == professionalId && p.Start < to && from < p.End).ToListAsync(cancellationToken);
        return rows.Select(p => (p.Start, p.End)).ToList();
    }

    public async Task<IReadOnlyList<(Guid EstablishmentId, Guid ProfessionalId)>> ListProfessionalEstablishmentsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await context.ProfessionalAvailabilityWindows.AsNoTracking().Select(w => new { w.EstablishmentId, w.ProfessionalId }).Distinct().ToListAsync(cancellationToken);
        return rows.Select(r => (r.EstablishmentId, r.ProfessionalId)).ToList();
    }
}
