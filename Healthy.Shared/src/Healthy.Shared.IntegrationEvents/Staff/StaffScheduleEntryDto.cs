namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// A recurring weekly slot in a staff schedule (e.g. Monday 09:00–17:00).
/// DayOfWeek: 0 = Sunday, 1 = Monday, ... 6 = Saturday. Times in "HH:mm" format.
/// </summary>
public sealed record StaffScheduleEntryDto
{
    public int DayOfWeek { get; init; }
    public string StartTime { get; init; } = string.Empty; // "HH:mm"
    public string EndTime { get; init; } = string.Empty;   // "HH:mm"
}
