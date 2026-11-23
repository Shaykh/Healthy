using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity Framework Core implementation of the appointment repository.
/// </summary>
public sealed class AppointmentRepository(AppointmentDbContext context) : IAppointmentRepository
{
    private readonly AppointmentDbContext _context = context;

    public async Task<Result<AppointmentAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

            if (appointment == null)
                return Result.Failure<AppointmentAggregate>(Error.NotFound("Appointment", id));

            return Result.Success(appointment);
        }
        catch (Exception ex)
        {
            return Result.Failure<AppointmentAggregate>(new Error("Internal", $"Error retrieving appointment: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<AppointmentAggregate>>> GetByPatientIdAsync(PatientId patientId, CancellationToken cancellationToken = default)
    {
        try
        {
            var appointments = await _context.Appointments
                .Where(a => a.PatientId.Value == patientId.Value)
                .OrderBy(a => a.AppointmentTime.StartTime)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<AppointmentAggregate>>(appointments);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<AppointmentAggregate>>(new Error("Internal", $"Error retrieving appointments by patient ID: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<AppointmentAggregate>>> GetByStaffIdAsync(StaffId staffId, CancellationToken cancellationToken = default)
    {
        try
        {
            var appointments = await _context.Appointments
                .Where(a => a.StaffId.Value == staffId.Value)
                .OrderBy(a => a.AppointmentTime.StartTime)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<AppointmentAggregate>>(appointments);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<AppointmentAggregate>>(new Error("Internal", $"Error retrieving appointments by staff ID: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<AppointmentAggregate>>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        try
        {
            var appointments = await _context.Appointments
                .Where(a => a.AppointmentTime.StartTime >= startDate && a.AppointmentTime.StartTime <= endDate)
                .OrderBy(a => a.AppointmentTime.StartTime)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<AppointmentAggregate>>(appointments);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<AppointmentAggregate>>(new Error("Internal", $"Error retrieving appointments by date range: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetAppointmentCountByStaffAndYearAsync(StaffId staffId, int year, CancellationToken cancellationToken = default)
    {
        try
        {
            var startOfYear = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfYear = new DateTime(year, 12, 31, 23, 59, 59, DateTimeKind.Utc);

            var count = await _context.Appointments
                .Where(a => a.StaffId.Value == staffId.Value &&
                           a.AppointmentTime.StartTime >= startOfYear &&
                           a.AppointmentTime.StartTime <= endOfYear)
                .CountAsync(cancellationToken);

            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error retrieving appointment count by staff and year: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> HasOverlappingAppointmentAsync(StaffId staffId, AppointmentTime appointmentTime, Guid? excludeAppointmentId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Appointments
                .Where(a => a.StaffId.Value == staffId.Value &&
                           a.AppointmentTime.StartTime < appointmentTime.EndTime &&
                           a.AppointmentTime.EndTime > appointmentTime.StartTime);

            // Exclude the current appointment if rescheduling
            if (excludeAppointmentId.HasValue)
            {
                query = query.Where(a => a.Id != excludeAppointmentId.Value);
            }

            // Exclude cancelled and no-show appointments from overlap check.
            // Compare the converted property itself (not its .Value, which EF Core cannot translate through the ValueConverter).
            query = query.Where(a => a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow);

            var hasOverlap = await query.AnyAsync(cancellationToken);

            return Result.Success(hasOverlap);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking for overlapping appointments: {ex.Message}"));
        }
    }

    public Task<Result> UpdateAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Appointments.Update(appointment);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error updating appointment: {ex.Message}")));
        }
    }

    public Task<Result> DeleteAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default)
    {
        try
        {
            appointment.Delete();
            _context.Appointments.Update(appointment);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error deleting appointment: {ex.Message}")));
        }
    }

    public async Task<Result<AppointmentAggregate>> AddWithCodeGenerationAsync(
        AppointmentAggregate appointment,
        string staffCode,
        DateTime dateReference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var appointmentYear = dateReference.Year;
            var startOfYear = new DateTime(appointmentYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfYear = new DateTime(appointmentYear, 12, 31, 23, 59, 59, DateTimeKind.Utc);

            var count = await _context.Appointments
                .Where(a => a.StaffId.Value == appointment.StaffId.Value &&
                           a.AppointmentTime.StartTime >= startOfYear &&
                           a.AppointmentTime.StartTime <= endOfYear)
                .CountAsync(cancellationToken);

            var numberInYear = count + 1;
            var code = AppointmentAggregate.GenerateCode(staffCode, numberInYear, dateReference);

            var setCodeResult = appointment.SetCode(code);
            if (setCodeResult.IsFailure)
                return Result.Failure<AppointmentAggregate>(setCodeResult.Error);

            await _context.Appointments.AddAsync(appointment, cancellationToken);
            return Result.Success(appointment);
        }
        catch (Exception ex)
        {
            return Result.Failure<AppointmentAggregate>(
                new Error("Internal", $"Error adding appointment with code generation: {ex.Message}"));
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        // Check if the exception is related to a unique constraint violation
        // PostgreSQL unique constraint violations typically contain "23505" (unique_violation)
        // or mention the constraint name in the message
        var message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("23505") ||
               message.Contains("duplicate key") ||
               message.Contains("unique constraint") ||
               message.Contains("IX_Appointments_Code");
    }
}
