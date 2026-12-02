namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Créneau hebdomadaire récurrent de l'emploi du temps d'un membre du personnel (par exemple lundi 09:00–17:00).
/// <c>DayOfWeek</c> : 0 = dimanche, 1 = lundi, ... 6 = samedi. Heures au format <c>HH:mm</c>.
/// </summary>
public sealed record StaffScheduleEntryDto
{
    /// <summary>Jour de la semaine : 0 = dimanche, 1 = lundi, ... 6 = samedi.</summary>
    public int DayOfWeek { get; init; }
    /// <summary>Heure de début, au format <c>HH:mm</c>.</summary>
    public string StartTime { get; init; } = string.Empty; // "HH:mm"
    /// <summary>Heure de fin, au format <c>HH:mm</c>.</summary>
    public string EndTime { get; init; } = string.Empty;   // "HH:mm"
}
