using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>
/// Créneau hebdomadaire récurrent du planning d'un membre du personnel (par exemple lundi de 09:00 à 17:00).
/// DayOfWeek : 0 = dimanche, 1 = lundi, ... 6 = samedi.
/// </summary>
public sealed record StaffScheduleEntry
{
    /// <summary>Jour de la semaine (0 = dimanche, 1 = lundi, ... 6 = samedi).</summary>
    public int DayOfWeek { get; init; }

    /// <summary>Heure de début du créneau (par exemple 09:00).</summary>
    public TimeOnly StartTime { get; init; }

    /// <summary>Heure de fin du créneau (par exemple 17:00). Doit être postérieure à <c>StartTime</c>.</summary>
    public TimeOnly EndTime { get; init; }

    public static Result<StaffScheduleEntry> Create(int dayOfWeek, TimeOnly startTime, TimeOnly endTime)
    {
        if (dayOfWeek < 0 || dayOfWeek > 6)
            return Result.Failure<StaffScheduleEntry>(Error.Validation("DayOfWeek must be between 0 (Sunday) and 6 (Saturday)."));

        if (endTime <= startTime)
            return Result.Failure<StaffScheduleEntry>(Error.Validation("EndTime must be after StartTime."));

        return Result.Success(new StaffScheduleEntry { DayOfWeek = dayOfWeek, StartTime = startTime, EndTime = endTime });
    }
}
