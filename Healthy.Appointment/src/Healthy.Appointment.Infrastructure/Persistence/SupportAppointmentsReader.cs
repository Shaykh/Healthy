using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Lecteur de la vue <c>support_patient_appointments</c> (D16), par <see cref="AppointmentSystemDbContext"/> (lecture seule à travers les établissements).</summary>
internal sealed class SupportAppointmentsReader(AppointmentSystemDbContext context) : ISupportAppointmentsReader
{
    /// <inheritdoc />
    public async Task<(IReadOnlyList<SupportAppointment> Items, int Total)> ListAsync(Guid patientId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.SupportPatientAppointments.AsNoTracking().Where(a => a.PatientId == patientId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(a => a.Start).ThenBy(a => a.Code).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (rows.Select(a => new SupportAppointment(a.Code, a.Start, a.ProfessionalDisplayName, a.SiteName, a.Status)).ToList(), total);
    }
}
