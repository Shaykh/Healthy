using System.Globalization;
using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Aggregates;

/// <summary>
/// Aggregate root representing an appointment.
/// </summary>
public sealed class Appointment : AggregateRoot
{
    public PatientId PatientId { get; private set; }
    public StaffId StaffId { get; private set; }
    public AppointmentTime AppointmentTime { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public string? CancellationReason { get; private set; }

    // EF Core requires a parameterless constructor
    private Appointment()
    {
        // Initialize with default values for EF Core
        // Note: These are temporary values for EF Core materialization
        PatientId = PatientId.CreateNew();
        StaffId = StaffId.CreateNew();
        AppointmentTime = AppointmentTime.FromDatabase(DateTime.UtcNow, DateTime.UtcNow.AddHours(1));
        Status = AppointmentStatus.Scheduled;
    }

    private Appointment(
        Guid id,
        PatientId patientId,
        StaffId staffId,
        AppointmentTime appointmentTime,
        string code,
        string? notes = null)
    {
        Id = id;
        PatientId = patientId;
        StaffId = staffId;
        AppointmentTime = appointmentTime;
        Status = AppointmentStatus.Scheduled;
        Code = code;
        Notes = notes;
    }

    /// <summary>
    /// Generates an appointment code following the pattern: {YY}{StaffCode}{NumberInYear}
    /// </summary>
    /// <param name="staffCode">The staff code.</param>
    /// <param name="numberInYear">The sequential number for this staff in the year.</param>
    /// <param name="dateReference">The date reference to determine the year (typically the appointment start time).</param>
    public static string GenerateCode(string staffCode, int numberInYear, DateTime dateReference)
    {
        var yearPart = dateReference.ToString("yy", CultureInfo.InvariantCulture);
        var numberPart = numberInYear.ToString("D4"); // 4-digit number with leading zeros

        return $"{yearPart}{staffCode}{numberPart}";
    }

    /// <summary>
    /// Creates a new appointment.
    /// </summary>
    /// <param name="code">The appointment code. Can be empty if code will be generated later by the repository.</param>
    public static async Task<Result<Appointment>> CreateAsync(
        PatientId patientId,
        StaffId staffId,
        AppointmentTime appointmentTime,
        string code = "",
        Func<StaffId, AppointmentTime, Task<Result<bool>>>? conflictChecker = null,
        string? notes = null)
    {
        // Check for conflicts if conflict checker is provided
        if (conflictChecker != null)
        {
            var conflictResult = await conflictChecker(staffId, appointmentTime);
            if (conflictResult.IsFailure)
                return Result.Failure<Appointment>(conflictResult.Error);

            if (conflictResult.Value)
                return Result.Failure<Appointment>(Error.Conflict($"Appointment time conflicts with existing appointment for staff member {staffId}."));
        }

        var appointment = new Appointment(
            Guid.NewGuid(),
            patientId,
            staffId,
            appointmentTime,
            code,
            notes);

        appointment.RaiseDomainEvent(new AppointmentCreatedEvent(
            appointment.Id,
            patientId,
            staffId,
            appointmentTime));

        return Result.Success(appointment);
    }

    /// <summary>
    /// Confirms the appointment.
    /// </summary>
    public Result Confirm()
    {
        if (!Status.CanTransitionTo(AppointmentStatus.Confirmed))
            return Result.Failure(Error.InvalidOperation($"Cannot confirm appointment with status {Status}."));

        Status = AppointmentStatus.Confirmed;
        RaiseDomainEvent(new AppointmentConfirmedEvent(Id, PatientId.Value));
        return Result.Success();
    }

    /// <summary>
    /// Cancels the appointment.
    /// </summary>
    public Result Cancel(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(Error.Validation("Cancellation reason is required."));

        if (!Status.CanTransitionTo(AppointmentStatus.Cancelled))
            return Result.Failure(Error.InvalidOperation($"Cannot cancel appointment with status {Status}."));

        Status = AppointmentStatus.Cancelled;
        CancellationReason = reason;

        RaiseDomainEvent(new AppointmentCancelledEvent(Id, PatientId.Value, reason));
        return Result.Success();
    }

    /// <summary>
    /// Reschedules the appointment to a new time.
    /// </summary>
    public Result Reschedule(AppointmentTime newAppointmentTime)
    {
        if (Status == AppointmentStatus.Cancelled)
            return Result.Failure(Error.InvalidOperation("Cannot reschedule a cancelled appointment."));

        if (Status == AppointmentStatus.Completed)
            return Result.Failure(Error.InvalidOperation("Cannot reschedule a completed appointment."));

        var oldAppointmentTime = AppointmentTime;
        AppointmentTime = newAppointmentTime;

        RaiseDomainEvent(new AppointmentRescheduledEvent(Id, PatientId.Value, oldAppointmentTime, newAppointmentTime));
        return Result.Success();
    }

    /// <summary>
    /// Marks the appointment as completed.
    /// </summary>
    public Result Complete()
    {
        if (!Status.CanTransitionTo(AppointmentStatus.Completed))
            return Result.Failure(Error.InvalidOperation($"Cannot complete appointment with status {Status}."));

        Status = AppointmentStatus.Completed;
        RaiseDomainEvent(new AppointmentCompletedEvent(Id, PatientId.Value));
        return Result.Success();
    }

    /// <summary>
    /// Marks the appointment as a no-show.
    /// </summary>
    public Result MarkAsNoShow()
    {
        if (!Status.CanTransitionTo(AppointmentStatus.NoShow))
            return Result.Failure(Error.InvalidOperation($"Cannot mark appointment with status {Status} as no-show."));

        Status = AppointmentStatus.NoShow;
        RaiseDomainEvent(new AppointmentNoShowEvent(Id, PatientId.Value));
        return Result.Success();
    }

    /// <summary>
    /// Updates the appointment notes.
    /// </summary>
    public void UpdateNotes(string? notes)
    {
        Notes = notes;
    }

    /// <summary>
    /// Sets the appointment code.
    /// This method is intended for use by the infrastructure layer during code generation.
    /// </summary>
    /// <param name="code">The code to set.</param>
    public Result SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result.Failure(Error.Validation("Code cannot be null or empty."));

        Code = code;
        return Result.Success();
    }

    /// <summary>
    /// Checks if this appointment overlaps with another appointment time.
    /// </summary>
    public bool OverlapsWith(AppointmentTime otherTime)
    {
        return AppointmentTime.OverlapsWith(otherTime);
    }
}
