namespace Healthy.Staff.Application.DTOs;

/// <summary>
/// Créneau hebdomadaire récurrent du planning d'un membre du personnel (par exemple lundi de 09:00 à 17:00).
/// DayOfWeek : 0 = dimanche, 1 = lundi, ... 6 = samedi.
/// </summary>
public sealed record StaffScheduleEntryDto
{
    public int DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
}
