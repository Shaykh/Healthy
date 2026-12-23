using System.Globalization;

namespace Healthy.Appointment.Application.Agenda;

/// <summary>Formats de l'agenda : heures locales <c>HH:mm</c> et instants UTC.</summary>
internal static class AgendaFormats
{
    /// <summary>Format des heures locales du contrat.</summary>
    public const string TimeFormat = "HH:mm";

    /// <summary>Lit une heure <c>HH:mm</c> ; <see langword="false"/> si elle est absente ou mal formée.</summary>
    public static bool TryParseTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    /// <summary>Met en forme une heure locale.</summary>
    public static string FormatTime(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>Ramène un instant à l'UTC (un instant sans fuseau est lu comme UTC).</summary>
    public static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
}
