using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.ValueObjects;

/// <summary>
/// Objet-valeur représentant la date et l'heure d'un rendez-vous.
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
    /// Crée un horaire de rendez-vous sans validation de date passée (pour un report ou un enregistrement historique).
    /// </summary>
    public static Result<AppointmentTime> CreateWithoutPastValidation(DateTime startTime, DateTime endTime)
    {
        if (startTime >= endTime)
            return Result.Failure<AppointmentTime>(Error.Validation("Start time must be before end time."));

        return Result.Success(new AppointmentTime(startTime, endTime));
    }

    /// <summary>
    /// Méthode interne permettant à EF Core de matérialiser l'objet depuis la base, sans validation.
    /// </summary>
    internal static AppointmentTime FromDatabase(DateTime startTime, DateTime endTime)
    {
        return new AppointmentTime(startTime, endTime);
    }

    public bool OverlapsWith(AppointmentTime other) => StartTime < other.EndTime && EndTime > other.StartTime;
}
