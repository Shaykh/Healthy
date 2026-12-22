namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Occurrence datée d'une plage de disponibilité (D7) : jour local déroulé en instants UTC.</summary>
/// <param name="RuleId">Plage d'origine.</param>
/// <param name="ProfessionalId">Praticien.</param>
/// <param name="SiteId">Site.</param>
/// <param name="Start">Début (UTC).</param>
/// <param name="End">Fin (UTC).</param>
/// <param name="OnlineBooking">Plage réservable en ligne.</param>
public sealed record AgendaOccurrence(Guid RuleId, Guid ProfessionalId, Guid SiteId, DateTime Start, DateTime End, bool OnlineBooking)
{
    /// <summary>
    /// Déroule les plages en occurrences datées qui recoupent <c>[fromUtc, toUtc)</c> (jour local en <paramref name="timeZone"/>, RG-048 ; validité de la plage respectée).
    /// Les plages non réservables en ligne sont conservées : l'agenda les montre. Fonction pure.
    /// </summary>
    public static IReadOnlyList<AgendaOccurrence> Expand(IEnumerable<AvailabilityRule> rules, DateTime fromUtc, DateTime toUtc, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(timeZone);
        if (toUtc <= fromUtc)
            return [];

        var ruleList = rules.ToList();
        var firstDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), timeZone)).AddDays(-1);
        var lastDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(toUtc, DateTimeKind.Utc), timeZone)).AddDays(1);

        var occurrences = new List<AgendaOccurrence>();
        for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
        {
            var isoWeekday = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
            foreach (var rule in ruleList.Where(r => r.Weekday == isoWeekday && r.IsValidOn(day)))
            {
                var start = ToUtc(day.ToDateTime(rule.StartTime), timeZone);
                var end = ToUtc(day.ToDateTime(rule.EndTime), timeZone);
                if (start < toUtc && fromUtc < end)
                    occurrences.Add(new AgendaOccurrence(rule.Id, rule.ProfessionalId, rule.SiteId, start, end, rule.OnlineBooking));
            }
        }

        return occurrences.OrderBy(o => o.Start).ThenBy(o => o.ProfessionalId).ThenBy(o => o.SiteId).ToList();
    }

    private static DateTime ToUtc(DateTime local, TimeZoneInfo timeZone) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), timeZone), DateTimeKind.Utc);
}
