using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
            var startOfYear = new DateTime(year, 1, 1);
            var endOfYear = new DateTime(year, 12, 31, 23, 59, 59);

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

            // Exclude cancelled and no-show appointments from overlap check
            query = query.Where(a => a.Status.Value != "Cancelled" && a.Status.Value != "NoShow");

            var hasOverlap = await query.AnyAsync(cancellationToken);

            return Result.Success(hasOverlap);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking for overlapping appointments: {ex.Message}"));
        }
    }

    public async Task<Result> UpdateAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Appointments.Update(appointment);
            await _context.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            return Result.Failure(Error.Conflict($"Concurrency conflict updating appointment: {ex.Message}"));
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error updating appointment: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error updating appointment: {ex.Message}"));
        }
    }

    public async Task<Result> DeleteAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default)
    {
        try
        {
            // Soft delete: mark as deleted instead of removing
            appointment.Delete();
            _context.Appointments.Update(appointment);
            await _context.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error deleting appointment: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error deleting appointment: {ex.Message}"));
        }
    }

    public async Task<Result<AppointmentAggregate>> AddWithCodeGenerationAsync(
        AppointmentAggregate appointment,
        string staffCode,
        DateTime dateReference,
        CancellationToken cancellationToken = default)
    {
        const int maxRetries = 5;
        var retryCount = 0;

        while (retryCount < maxRetries)
        {
            try
            {
                // Use a transaction to ensure atomicity (if supported by the database)
                IDbContextTransaction? transaction = null;
                try
                {
                    transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                }
                catch (NotSupportedException)
                {
                    // InMemory database doesn't support transactions
                    // Continue without transaction - SaveChanges is already atomic
                }

                try
                {
                    // Get appointment count for this staff in the appointment year
                    var appointmentYear = dateReference.Year;
                    var startOfYear = new DateTime(appointmentYear, 1, 1);
                    var endOfYear = new DateTime(appointmentYear, 12, 31, 23, 59, 59);

                    var count = await _context.Appointments
                        .Where(a => a.StaffId.Value == appointment.StaffId.Value &&
                                   a.AppointmentTime.StartTime >= startOfYear &&
                                   a.AppointmentTime.StartTime <= endOfYear)
                        .CountAsync(cancellationToken);

                    var numberInYear = count + 1;
                    var code = AppointmentAggregate.GenerateCode(staffCode, numberInYear, dateReference);

                    // Set the code on the appointment
                    var setCodeResult = appointment.SetCode(code);
                    if (setCodeResult.IsFailure)
                    {
                        if (transaction != null)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            await transaction.DisposeAsync();
                        }
                        return Result.Failure<AppointmentAggregate>(setCodeResult.Error);
                    }

                    // Add and save
                    await _context.Appointments.AddAsync(appointment, cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);

                    if (transaction != null)
                    {
                        await transaction.CommitAsync(cancellationToken);
                        await transaction.DisposeAsync();
                    }

                    return Result.Success(appointment);
                }
                catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
                {
                    if (transaction != null)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        await transaction.DisposeAsync();
                    }
                    retryCount++;

                    if (retryCount >= maxRetries)
                    {
                        return Result.Failure<AppointmentAggregate>(
                            Error.Conflict($"Failed to generate unique code after {maxRetries} attempts: {ex.Message}"));
                    }

                    // Wait a small random amount before retrying to reduce collision probability
                    await Task.Delay(Random.Shared.Next(10, 50), cancellationToken);
                    continue;
                }
            }
            catch (NotSupportedException)
            {
                // If transaction is not supported, try without transaction
                // This handles the case where BeginTransactionAsync throws
                try
                {
                    var appointmentYear = dateReference.Year;
                    var startOfYear = new DateTime(appointmentYear, 1, 1);
                    var endOfYear = new DateTime(appointmentYear, 12, 31, 23, 59, 59);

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
                    await _context.SaveChangesAsync(cancellationToken);

                    return Result.Success(appointment);
                }
                catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
                {
                    retryCount++;
                    if (retryCount >= maxRetries)
                    {
                        return Result.Failure<AppointmentAggregate>(
                            Error.Conflict($"Failed to generate unique code after {maxRetries} attempts: {ex.Message}"));
                    }
                    await Task.Delay(Random.Shared.Next(10, 50), cancellationToken);
                    continue;
                }
            }
            catch (Exception ex)
            {
                return Result.Failure<AppointmentAggregate>(
                    new Error("Internal", $"Error adding appointment with code generation: {ex.Message}"));
            }
        }

        return Result.Failure<AppointmentAggregate>(
            new Error("Internal", "Failed to generate unique code after maximum retries."));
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
