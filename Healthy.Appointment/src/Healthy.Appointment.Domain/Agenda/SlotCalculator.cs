namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Calcul des créneaux libres à la demande (D3, RG-030, RG-031, RG-048) : pour chaque plage valide du jour local, des créneaux de la durée de l'acte, au pas de la
/// durée à partir du début de la plage, entièrement contenus dans la plage ; retirés ceux qui commencent avant le délai minimal ou après l'horizon, et ceux qui
/// recoupent une période occupée (tous établissements confondus). Fonction pure : aucune dépendance, ni horloge ni base.
/// </summary>
public static class SlotCalculator
{
    /// <summary>Horizon de réservation par défaut (jours), si l'établissement n'a pas de paramètres reçus.</summary>
    public const int DefaultHorizonDays = 60;

    /// <summary>Délai minimal par défaut (heures).</summary>
    public const int DefaultMinimumNoticeHours = 2;

    /// <summary>
    /// Calcule les créneaux libres dont le début est dans <c>[fromUtc, toUtc)</c>.
    /// </summary>
    /// <param name="professionalId">Praticien (entre dans l'identifiant déterministe).</param>
    /// <param name="actId">Acte demandé : seules les plages qui le proposent comptent.</param>
    /// <param name="durationMinutes">Durée de l'acte, strictement positive.</param>
    /// <param name="rules">Plages du praticien (tous sites ; le filtre par site est fait par l'appelant ou par <paramref name="siteId"/>).</param>
    /// <param name="occupied">Périodes occupées du praticien, tous établissements confondus (UTC, demi-ouvertes).</param>
    /// <param name="horizonDays">Horizon de réservation de l'établissement.</param>
    /// <param name="minimumNoticeHours">Délai minimal de l'établissement.</param>
    /// <param name="fromUtc">Début de la fenêtre (UTC).</param>
    /// <param name="toUtc">Fin de la fenêtre (UTC, exclue).</param>
    /// <param name="nowUtc">Instant courant (UTC).</param>
    /// <param name="timeZone">Fuseau local des plages (<c>Africa/Abidjan</c>).</param>
    /// <param name="onlineOnly">Ne retient que les plages réservables en ligne (route publique).</param>
    /// <param name="siteId">Restreint à un site, ou <see langword="null"/>.</param>
    public static IReadOnlyList<FreeSlot> Compute(
        Guid professionalId,
        Guid actId,
        int durationMinutes,
        IEnumerable<AvailabilityRule> rules,
        IReadOnlyCollection<(DateTime Start, DateTime End)> occupied,
        int horizonDays,
        int minimumNoticeHours,
        DateTime fromUtc,
        DateTime toUtc,
        DateTime nowUtc,
        TimeZoneInfo timeZone,
        bool onlineOnly = true,
        Guid? siteId = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(timeZone);
        if (durationMinutes <= 0 || toUtc <= fromUtc)
            return [];

        var earliest = nowUtc.AddHours(minimumNoticeHours);
        var latest = nowUtc.AddDays(horizonDays);
        var step = TimeSpan.FromMinutes(durationMinutes);

        var applicable = rules
            .Where(r => r.ActIds.Contains(actId) && (!onlineOnly || r.OnlineBooking) && (siteId is null || r.SiteId == siteId))
            .ToList();
        if (applicable.Count == 0)
            return [];

        var firstDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), timeZone)).AddDays(-1);
        var lastDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(toUtc, DateTimeKind.Utc), timeZone)).AddDays(1);

        var slots = new List<FreeSlot>();
        for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
        {
            var isoWeekday = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
            foreach (var rule in applicable.Where(r => r.Weekday == isoWeekday && r.IsValidOn(day)))
            {
                for (var offset = TimeSpan.Zero; rule.StartTime.ToTimeSpan() + offset + step <= rule.EndTime.ToTimeSpan(); offset += step)
                {
                    var localStart = day.ToDateTime(TimeOnly.MinValue) + rule.StartTime.ToTimeSpan() + offset;
                    var start = ToUtc(localStart, timeZone);
                    var end = start + step;
                    if (start < fromUtc || start >= toUtc || start < earliest || start > latest)
                        continue;
                    if (occupied.Any(o => o.Start < end && start < o.End))
                        continue;

                    slots.Add(new FreeSlot(SlotId.Create(professionalId, rule.SiteId, actId, start), professionalId, rule.SiteId, actId, start, end));
                }
            }
        }

        return slots.OrderBy(s => s.Start).ThenBy(s => s.SiteId).ToList();
    }

    private static DateTime ToUtc(DateTime local, TimeZoneInfo timeZone) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), timeZone), DateTimeKind.Utc);
}
