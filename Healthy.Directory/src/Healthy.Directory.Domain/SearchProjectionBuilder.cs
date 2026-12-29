namespace Healthy.Directory.Domain;

/// <summary>
/// Données lues pour recalculer les lignes de recherche d'un établissement (D3) : l'établissement et ses sites, ses paramètres en vigueur, ses appartenances, et les
/// projections transverses (états de vérification, profils, actes, disponibilités, catalogue CMU, libellés de spécialités).
/// </summary>
public sealed record SearchProjectionInput(
    Establishment Establishment,
    IReadOnlyList<Site> Sites,
    EstablishmentSettings? Settings,
    IReadOnlyList<EstablishmentPractitioner> Members,
    IReadOnlyDictionary<Guid, ProfessionalState> States,
    IReadOnlyDictionary<Guid, PractitionerProfile> Profiles,
    IReadOnlyList<PublicAct> Acts,
    IReadOnlyList<PractitionerAvailability> Availabilities,
    bool AcceptsCmu,
    IReadOnlyDictionary<string, string> SpecialtyLabels);

/// <summary>
/// Calcul pur (D3, RG-020) des lignes de <c>search_entries</c> d'un établissement. Un établissement apparaît s'il est <c>published</c> ; un praticien apparaît dans cet
/// établissement s'il est vérifié (donc non suspendu, ni retiré), membre actif <c>practitioner</c>, a un profil (nom affiché) et au moins un acte non supprimé ; une ligne
/// par site pour chacun. Le résultat ne dépend que de l'entrée : le recalcul est idempotent et indifférent à l'ordre des événements.
/// </summary>
public static class SearchProjectionBuilder
{
    /// <summary>Calcule les lignes ; liste vide si l'établissement n'est pas publié.</summary>
    public static IReadOnlyList<SearchEntry> Build(SearchProjectionInput input, DateTime now)
    {
        var establishment = input.Establishment;
        if (establishment.Status != EstablishmentStatus.Published || input.Sites.Count == 0)
            return [];

        var paymentMeans = PaymentMeansOf(input.Settings);
        var practitioners = QualifyingPractitioners(input).ToList();
        var entries = new List<SearchEntry>();

        foreach (var site in input.Sites.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id))
        {
            foreach (var (professionalId, profile, acts) in practitioners)
            {
                var specialties = profile.SpecialtyCodes.Select(code => input.SpecialtyLabels.GetValueOrDefault(code) ?? code);
                var text = string.Join(' ', new[] { profile.DisplayName }.Concat(specialties).Append(establishment.Name));
                entries.Add(SearchEntry.Create(
                    SearchKinds.Professional, professionalId, site, establishment, profile.DisplayName, text, profile.SpecialtyCodes, profile.Profession, profile.Gender,
                    acts.Min(a => a.FeeXof), input.AcceptsCmu, paymentMeans, NextAvailable(input, [professionalId], site.Id), now));
            }

            var unionSpecialties = practitioners.SelectMany(p => p.Profile.SpecialtyCodes).Distinct(StringComparer.Ordinal).ToList();
            var establishmentText = string.Join(' ', new[] { establishment.Name }.Concat(unionSpecialties.Select(code => input.SpecialtyLabels.GetValueOrDefault(code) ?? code)));
            int? establishmentFee = practitioners.Count == 0 ? null : practitioners.Min(p => p.Acts.Min(a => a.FeeXof));
            entries.Add(SearchEntry.Create(
                SearchKinds.Establishment, establishment.Id, site, establishment, establishment.Name, establishmentText, unionSpecialties, null, null,
                establishmentFee, input.AcceptsCmu, paymentMeans, NextAvailable(input, practitioners.Select(p => p.ProfessionalId).ToList(), site.Id), now));
        }

        return entries;
    }

    /// <summary>
    /// Moyens de paiement déduits des paramètres : <c>on_site</c> si le paiement sur place est autorisé, <c>online</c> si un acompte en ligne est exigé
    /// (pourcentage non nul). Les paramètres ne portent pas de liste plus fine.
    /// Les fiches publiques ne lisent ici que <c>on_site</c> : depuis l'itération 17, <c>online</c> se décide à la lecture (paiement en ligne activé, acte payant).
    /// </summary>
    public static string[] PaymentMeansOf(EstablishmentSettings? settings)
    {
        var means = new List<string>();
        if (settings?.OnSitePaymentAllowed ?? EstablishmentSettingsBounds.DefaultOnSitePaymentAllowed)
            means.Add("on_site");
        if (settings is { DepositPercent: > 0 })
            means.Add("online");
        return means.ToArray();
    }

    private static IEnumerable<(Guid ProfessionalId, PractitionerProfile Profile, List<PublicAct> Acts)> QualifyingPractitioners(SearchProjectionInput input)
    {
        var professionalIds = input.Members.Where(m => m.IsActivePractitioner).Select(m => m.ProfessionalId!.Value).Distinct().Order();
        foreach (var professionalId in professionalIds)
        {
            if (!input.States.TryGetValue(professionalId, out var state) || !state.IsVerified)
                continue;
            if (!input.Profiles.TryGetValue(professionalId, out var profile) || string.IsNullOrWhiteSpace(profile.DisplayName))
                continue;
            var acts = input.Acts.Where(a => a.ProfessionalId == professionalId && a.EstablishmentId == input.Establishment.Id && !a.Deleted).ToList();
            if (acts.Count == 0)
                continue;

            yield return (professionalId, profile, acts);
        }
    }

    private static DateTime? NextAvailable(SearchProjectionInput input, IReadOnlyCollection<Guid> professionalIds, Guid siteId) =>
        input.Availabilities
            .Where(a => a.SiteId == siteId && professionalIds.Contains(a.ProfessionalId) && a.NextAvailableAt.HasValue)
            .Select(a => a.NextAvailableAt)
            .Min();
}
