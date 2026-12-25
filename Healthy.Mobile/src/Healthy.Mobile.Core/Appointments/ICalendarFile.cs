using System.Globalization;
using System.Text;

namespace Healthy.Mobile.Core.Appointments;

/// <summary>Enregistre un fichier iCalendar et l'ouvre par l'application d'agenda du téléphone ou le partage (implémenté par l'application).</summary>
public interface ICalendarPublisher
{
    /// <summary>Publie le fichier.</summary>
    Task PublishAsync(string fileName, string content);

    /// <summary>Supprime le fichier écrit (fin de session).</summary>
    void Clear();
}

/// <summary>
/// Événement iCalendar d'un rendez-vous (RFC 5545, US-038) : titre neutre, praticien, lieu et heures. <b>Ni motif, ni acte, ni spécialité, ni nom du
/// patient.</b>
/// </summary>
public static class ICalendarFile
{
    /// <summary>Nom du fichier proposé.</summary>
    public const string FileName = "rendez-vous-seneya.ics";

    private const int LineLimit = 75;

    /// <summary>Contenu du fichier.</summary>
    /// <param name="id">Identifiant du rendez-vous (identifiant unique de l'événement).</param>
    /// <param name="title">Titre neutre, déjà traduit.</param>
    /// <param name="professionalName">Praticien.</param>
    /// <param name="siteName">Lieu.</param>
    /// <param name="start">Début.</param>
    /// <param name="end">Fin.</param>
    /// <param name="now">Date de création de l'événement.</param>
    public static string Build(Guid id, string title, string professionalName, string siteName, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        var text = new StringBuilder();
        foreach (var line in new[]
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//Seneya//Mobile//FR",
            "BEGIN:VEVENT",
            $"UID:{id}@seneya",
            $"DTSTAMP:{Instant(now)}",
            $"DTSTART:{Instant(start)}",
            $"DTEND:{Instant(end)}",
            $"SUMMARY:{Escape(title)}",
            $"DESCRIPTION:{Escape(professionalName)}",
            $"LOCATION:{Escape(siteName)}",
            "END:VEVENT",
            "END:VCALENDAR",
        })
        {
            AppendFolded(text, line);
        }

        return text.ToString();
    }

    private static string Instant(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    private static string Escape(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace(";", "\\;", StringComparison.Ordinal)
        .Replace(",", "\\,", StringComparison.Ordinal)
        .Replace("\r\n", "\\n", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal)
        .Replace("\r", "\\n", StringComparison.Ordinal);

    /// <summary>Replie une ligne à 75 octets (UTF-8), sans couper un caractère ; les suites commencent par une espace.</summary>
    private static void AppendFolded(StringBuilder text, string line)
    {
        var size = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            if (size + rune.Utf8SequenceLength > LineLimit)
            {
                text.Append("\r\n ");
                size = 1;
            }

            text.Append(rune.ToString());
            size += rune.Utf8SequenceLength;
        }

        text.Append("\r\n");
    }
}
