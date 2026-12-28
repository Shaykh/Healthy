using System.Globalization;
using System.Text.RegularExpressions;

namespace Healthy.Notification.Domain.Scheduling;

/// <summary>
/// Échéances des rappels selon les <c>reminders</c> d'un établissement (RG-039, RG-083) : <c>D-1@HH:MM</c> (la veille à l'heure locale) ou <c>PT&lt;n&gt;H</c> / <c>PT&lt;n&gt;M</c> avant le début.
/// </summary>
public static partial class ReminderSchedule
{
    /// <summary>Rappels par défaut d'un établissement sans version connue.</summary>
    public static readonly IReadOnlyList<string> Default = ["D-1@18:00", "PT2H"];

    /// <summary>Calcule l'échéance (UTC) d'un rappel ; <see langword="null"/> si la valeur n'est pas reconnue.</summary>
    public static DateTime? DueAt(string offset, DateTime startUtc, TimeZoneInfo timeZone)
    {
        var start = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        var dayBefore = DayBeforePattern().Match(offset);
        if (dayBefore.Success)
        {
            var localDay = TimeZoneInfo.ConvertTimeFromUtc(start, timeZone).Date.AddDays(-1);
            var local = localDay.AddHours(Number(dayBefore, "h")).AddMinutes(Number(dayBefore, "m"));
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), timeZone);
        }

        var duration = DurationPattern().Match(offset);
        if (!duration.Success)
            return null;

        var amount = Number(duration, "n");
        return duration.Groups["unit"].Value == "H" ? start.AddHours(-amount) : start.AddMinutes(-amount);
    }

    /// <summary>Échéances distinctes et encore à venir (<c>&gt; nowUtc</c>), de la plus proche à la plus lointaine : un rappel passé n'est jamais envoyé.</summary>
    public static IReadOnlyList<DateTime> UpcomingDueTimes(IReadOnlyList<string> offsets, DateTime startUtc, DateTime nowUtc, TimeZoneInfo timeZone) =>
        [.. offsets.Select(offset => DueAt(offset, startUtc, timeZone)).OfType<DateTime>().Where(due => due > nowUtc).Distinct().Order()];

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex("^D-1@(?<h>[01][0-9]|2[0-3]):(?<m>[0-5][0-9])$")]
    private static partial Regex DayBeforePattern();

    [GeneratedRegex("^PT(?<n>[1-9][0-9]{0,2})(?<unit>[HM])$")]
    private static partial Regex DurationPattern();
}
