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
    /// Gets the count of appointments for a staff member in a specific year.
    /// </summary>
    Task<Result<int>> GetAppointmentCountByStaffAndYearAsync(StaffId staffId, int year, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if there are any overlapping appointments for a staff member at the given time.
    /// </summary>
    Task<Result<bool>> HasOverlappingAppointmentAsync(StaffId staffId, AppointmentTime appointmentTime, Guid? excludeAppointmentId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new appointment with automatic code generation.
    /// This method generates the code atomically within a transaction to prevent race conditions.
    /// </summary>
    /// <param name="appointment">The appointment to add (without a code set).</param>
    /// <param name="staffCode">The staff code for code generation.</param>
    /// <param name="dateReference">The date reference for code generation (typically the appointment start time).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The appointment with the generated code, or an error if the operation failed.</returns>
    Task<Result<AppointmentAggregate>> AddWithCodeGenerationAsync(
        AppointmentAggregate appointment,
        string staffCode,
        DateTime dateReference,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing appointment.
    /// </summary>
    Task<Result> UpdateAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an appointment.
    /// </summary>
    Task<Result> DeleteAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);
}
