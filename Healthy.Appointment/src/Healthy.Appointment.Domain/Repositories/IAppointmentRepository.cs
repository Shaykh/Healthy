using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.ValueObjects;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Repository interface for appointment aggregate.
/// </summary>
public interface IAppointmentRepository
{
    /// <summary>
    /// Gets an appointment by its ID.
    /// </summary>
    Task<Result<AppointmentAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all appointments for a specific patient.
    /// </summary>
    Task<Result<IEnumerable<AppointmentAggregate>>> GetByPatientIdAsync(PatientId patientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all appointments for a specific staff member.
    /// </summary>
    Task<Result<IEnumerable<AppointmentAggregate>>> GetByStaffIdAsync(StaffId staffId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets appointments within a date range.
    /// </summary>
    Task<Result<IEnumerable<AppointmentAggregate>>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if there are any overlapping appointments for a staff member at the given time.
    /// </summary>
    Task<Result<bool>> HasOverlappingAppointmentAsync(StaffId staffId, AppointmentTime appointmentTime, Guid? excludeAppointmentId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new appointment.
    /// </summary>
    Task<Result> AddAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing appointment.
    /// </summary>
    Task<Result> UpdateAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an appointment.
    /// </summary>
    Task<Result> DeleteAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);
}
