using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Domain.ValueObjects;

/// <summary>
/// Value object representing the date and time of an appointment.
/// </summary>
public sealed record AppointmentTime
{
    public DateTime StartTime { get; }
    public DateTime EndTime { get; }
    public TimeSpan Duration => EndTime - StartTime;

    private AppointmentTime(DateTime startTime, DateTime endTime)
    {
        StartTime = startTime;
        EndTime = endTime;
    }

    public static Result<AppointmentTime> Create(DateTime startTime, DateTime endTime)
    {
        if (startTime >= endTime)
            return Result.Failure<AppointmentTime>(Error.Validation("Start time must be before end time."));

        if (startTime < DateTime.UtcNow)
            return Result.Failure<AppointmentTime>(Error.Validation("Appointment cannot be scheduled in the past."));

        return Result.Success(new AppointmentTime(startTime, endTime));
    }

    public static Result<AppointmentTime> Create(DateTime startTime, TimeSpan duration)
    {
        return Create(startTime, startTime.Add(duration));
    }

    /// <summary>
    /// Creates an appointment time without past date validation (for rescheduling or historical records).
    /// </summary>
    public static Result<AppointmentTime> CreateWithoutPastValidation(DateTime startTime, DateTime endTime)
    {
        if (startTime >= endTime)
            return Result.Failure<AppointmentTime>(Error.Validation("Start time must be before end time."));

        return Result.Success(new AppointmentTime(startTime, endTime));
    }

    /// <summary>
    /// Internal method for EF Core to materialize from database without validation.
    /// </summary>
    internal static AppointmentTime FromDatabase(DateTime startTime, DateTime endTime)
    {
        return new AppointmentTime(startTime, endTime);
    }

    public bool OverlapsWith(AppointmentTime other) => StartTime < other.EndTime && EndTime > other.StartTime;
}
