using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Kiota.Abstractions.Serialization;

namespace Healthy.Mobile.Core.Directory;

/// <summary>
/// Horaires d'un site (objet libre du contrat), une ligne par entrée : le texte saisi (<c>text</c>) seul, sinon les jours
/// (<c>monday</c> à <c>sunday</c>) traduits et rangés du lundi au dimanche, puis les autres clés telles quelles (même règle que le web).
/// </summary>
internal static partial class OpeningHoursText
{
    private static readonly string[] Weekdays = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];

    /// <summary>Texte affiché dans la langue de l'application ; <see langword="null"/> si rien n'est lisible.</summary>
    public static string? From(IDictionary<string, object>? hours)
    {
        if (hours is null)
        {
            return null;
        }

        if (hours.TryGetValue("text", out var text) && Describe(text) is { Length: > 0 } free)
        {
            return free;
        }

        var lines = hours
            .Select(pair => (Day: Array.IndexOf(Weekdays, pair.Key), pair.Key, Text: Describe(pair.Value)))
            .Where(line => line.Text.Length > 0)
            .OrderBy(line => line.Day < 0 ? Weekdays.Length : line.Day)
            .Select(line => $"{(line.Day < 0 ? line.Key : DayName(line.Day))} : {line.Text}")
            .ToList();
        return lines.Count > 0 ? string.Join('\n', lines) : null;
    }

    private static string DayName(int index)
    {
        var culture = CultureInfo.CurrentUICulture;
        var name = culture.DateTimeFormat.GetDayName((DayOfWeek)((index + 1) % 7));
        return char.ToUpper(name[0], culture) + name[1..];
    }

    private static string Describe(object? value) => value switch
    {
        UntypedArray array => string.Join(", ", array.GetValue().Select(Describe).Where(item => item.Length > 0)),
        UntypedString text => Spaced(text.GetValue()),
        string text => Spaced(text),
        _ => string.Empty,
    };

    private static string Spaced(string? text) => TimeRange().Replace((text ?? string.Empty).Trim(), "$1 – $2");

    [GeneratedRegex(@"(\d{2}:\d{2})\s*-\s*(\d{2}:\d{2})")]
    private static partial Regex TimeRange();
}
