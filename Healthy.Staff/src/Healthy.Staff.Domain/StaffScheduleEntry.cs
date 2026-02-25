using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>
/// Represents a recurring weekly slot in a staff member's schedule (e.g. Monday 09:00–17:00).
/// DayOfWeek: 0 = Sunday, 1 = Monday, ... 6 = Saturday.
/// </summary>
public sealed record StaffScheduleEntry
{
    /// <summary>Day of week (0 = Sunday, 1 = Monday, ... 6 = Saturday).</summary>
    public int DayOfWeek { get; init; }

    /// <summary>Start time of the slot (e.g. 09:00).</summary>
    public TimeOnly StartTime { get; init; }

    /// <summary>End time of the slot (e.g. 17:00). Must be after StartTime.</summary>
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
