namespace Healthy.Staff.Application.DTOs;

/// <summary>
/// A recurring weekly slot in a staff member's schedule (e.g. Monday 09:00–17:00).
/// DayOfWeek: 0 = Sunday, 1 = Monday, ... 6 = Saturday.
/// </summary>
public sealed record StaffScheduleEntryDto
{
    public int DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
}
