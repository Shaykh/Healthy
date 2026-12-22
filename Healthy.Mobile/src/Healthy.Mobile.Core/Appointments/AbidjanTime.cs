namespace Healthy.Mobile.Core.Appointments;

/// <summary>Heures de la plateforme : toujours <c>Africa/Abidjan</c> (UTC+0, sans heure d'été), jamais le fuseau de l'appareil (RG-048).</summary>
public static class AbidjanTime
{
    private static readonly TimeZoneInfo Zone = Resolve();

    /// <summary>Convertit un instant en heure d'Abidjan.</summary>
    public static DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);

    /// <summary>Jour (à Abidjan) d'un instant.</summary>
    public static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(ToLocal(instant).DateTime);

    /// <summary>Minuit (à Abidjan) d'un jour.</summary>
    public static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), Zone.GetUtcOffset(day.ToDateTime(TimeOnly.MinValue)));

    private static TimeZoneInfo Resolve()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Abidjan");
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Appareil sans base de fuseaux : Abidjan est à UTC+0 toute l'année.
            return TimeZoneInfo.Utc;
        }
    }
}
