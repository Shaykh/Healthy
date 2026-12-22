namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Première disponibilité réservable en ligne d'un praticien, par site (D8) : plus petit début de créneau libre, tous actes réservables en ligne confondus (durée de l'acte,
/// horizon et délai minimal de l'établissement, moins les périodes occupées de tous les établissements). Fonction pure ; la recherche avance par fenêtres de sept jours et
/// s'arrête dès que chaque site a une valeur, pour rester bornée quand les premiers créneaux sont proches.
/// </summary>
public static class NextAvailabilityCalculator
{
    private const int StepDays = 7;

    /// <summary>Calcule, pour chaque site de <paramref name="rules"/> qui a un créneau, le début du premier créneau libre (UTC).</summary>
    /// <param name="professionalId">Praticien.</param>
    /// <param name="acts">Actes du praticien (supprimés et non réservables en ligne ignorés).</param>
    /// <param name="rules">Plages du praticien dans l'établissement, sites inactifs déjà retirés.</param>
    /// <param name="occupied">Périodes occupées du praticien, tous établissements confondus.</param>
    /// <param name="horizonDays">Horizon de réservation.</param>
    /// <param name="minimumNoticeHours">Délai minimal.</param>
    /// <param name="nowUtc">Instant courant.</param>
    /// <param name="timeZone">Fuseau local des plages.</param>
    public static IReadOnlyDictionary<Guid, DateTime> FirstPerSite(
        Guid professionalId,
        IEnumerable<AgendaAct> acts,
        IReadOnlyCollection<AvailabilityRule> rules,
        IReadOnlyCollection<(DateTime Start, DateTime End)> occupied,
        int horizonDays,
        int minimumNoticeHours,
        DateTime nowUtc,
        TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(acts);
        ArgumentNullException.ThrowIfNull(rules);
        var bookable = acts.Where(a => !a.Deleted && a.OnlineBooking && a.ProfessionalId == professionalId).ToList();
        var pending = rules.Where(r => r.OnlineBooking).Select(r => r.SiteId).ToHashSet();
        var result = new Dictionary<Guid, DateTime>();
        if (bookable.Count == 0 || pending.Count == 0)
            return result;

        var horizonEnd = nowUtc.AddDays(horizonDays);
        for (var from = nowUtc; from <= horizonEnd && pending.Count > 0; from = from.AddDays(StepDays))
        {
            var to = from.AddDays(StepDays);
            foreach (var act in bookable)
            {
                foreach (var slot in SlotCalculator.Compute(
                    professionalId, act.Id, act.DurationMinutes, rules, occupied, horizonDays, minimumNoticeHours, from, to, nowUtc, timeZone, onlineOnly: true))
                {
                    if (!result.TryGetValue(slot.SiteId, out var current) || slot.Start < current)
                        result[slot.SiteId] = slot.Start;
                }
            }

            // Une valeur trouvée dans cette fenêtre est la plus petite de son site : les fenêtres suivantes sont postérieures.
            pending.ExceptWith(result.Keys);
        }

        return result;
    }
}
