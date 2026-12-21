namespace Healthy.Directory.Domain;

/// <summary>Valeurs de <see cref="SearchEntry.Kind"/> et listes fermées de la recherche.</summary>
public static class SearchKinds
{
    /// <summary>Entrée d'un praticien.</summary>
    public const string Professional = "professional";

    /// <summary>Entrée d'un établissement.</summary>
    public const string Establishment = "establishment";

    /// <summary>Mode : en présentiel.</summary>
    public const string InPerson = "in_person";

    /// <summary>Mode : téléconsultation.</summary>
    public const string Teleconsultation = "teleconsultation";

    /// <summary>Mode : visite à domicile.</summary>
    public const string HomeVisit = "home_visit";

    /// <summary>Modes du contrat.</summary>
    public static readonly IReadOnlySet<string> Modes = new HashSet<string>(StringComparer.Ordinal) { InPerson, Teleconsultation, HomeVisit };

    /// <summary>Genres du contrat.</summary>
    public static readonly IReadOnlySet<string> Genders = new HashSet<string>(StringComparer.Ordinal) { "female", "male" };
}

/// <summary>
/// Ligne de la projection de recherche <c>search_entries</c> (DAT § 7, itération 14, D3) : une ligne par (praticien, site) et par (établissement, site) <b>publiés</b>
/// (RG-020). <b>Données publiques seulement</b> (aucun téléphone, aucune donnée de santé) : la table n'est pas sous RLS, exception figée par
/// <c>PublicTablesArchitectureTests</c>. La clé est (<see cref="Kind"/>, <see cref="TargetId"/>, <see cref="SiteId"/>). Les lignes d'un établissement sont recalculées
/// en bloc par <see cref="SearchProjectionBuilder"/> : elles ne sont jamais modifiées une à une.
/// </summary>
public sealed class SearchEntry
{
    private SearchEntry()
    {
    }

    /// <summary><see cref="SearchKinds.Professional"/> ou <see cref="SearchKinds.Establishment"/>.</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Identifiant du professionnel ou de l'établissement.</summary>
    public Guid TargetId { get; private set; }

    /// <summary>Identifiant du site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Établissement de la ligne ; pas de marqueur de portée : la table est publique.</summary>
    public Guid EstablishmentId { get; private set; }

    /// <summary>Nom de l'établissement.</summary>
    public string EstablishmentName { get; private set; } = string.Empty;

    /// <summary>Type de l'établissement.</summary>
    public string EstablishmentKind { get; private set; } = string.Empty;

    /// <summary>Nom affiché (praticien ou établissement).</summary>
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>Nom sans accents ni majuscules (index de similarité, RG-023).</summary>
    public string NameNormalized { get; private set; } = string.Empty;

    /// <summary>Texte indexé (nom, spécialités, établissement), sans accents ; alimente <c>search_vector</c>.</summary>
    public string SearchText { get; private set; } = string.Empty;

    /// <summary>Codes des spécialités (<c>specialty_codes</c>).</summary>
    public string[] SpecialtyCodes { get; private set; } = [];

    /// <summary>Code de la profession (praticien).</summary>
    public string? ProfessionCode { get; private set; }

    /// <summary>Genre du praticien (<c>female</c>, <c>male</c>), ou <see langword="null"/>.</summary>
    public string? Gender { get; private set; }

    /// <summary>Code de la commune du site.</summary>
    public string CommuneCode { get; private set; } = string.Empty;

    /// <summary>Code du quartier du site.</summary>
    public string? NeighbourhoodCode { get; private set; }

    /// <summary>Nom du site.</summary>
    public string SiteName { get; private set; } = string.Empty;

    /// <summary>Adresse du site (donnée publique de la fiche).</summary>
    public string? AddressLine { get; private set; }

    /// <summary>Point de repère du site.</summary>
    public string? Landmark { get; private set; }

    /// <summary>Horaires du site (JSON tel que saisi).</summary>
    public string? OpeningHoursJson { get; private set; }

    /// <summary>Latitude du site, ou <see langword="null"/>.</summary>
    public double? Latitude { get; private set; }

    /// <summary>Longitude du site, ou <see langword="null"/>.</summary>
    public double? Longitude { get; private set; }

    /// <summary>Tarif « à partir de » (acte le plus bas, RG-025), ou <see langword="null"/>.</summary>
    public int? FeeMinXof { get; private set; }

    /// <summary>Établissement conventionné au catalogue CMU en vigueur.</summary>
    public bool AcceptsCmu { get; private set; }

    /// <summary>Modes de consultation (<see cref="SearchKinds"/>).</summary>
    public string[] Modes { get; private set; } = [];

    /// <summary>Moyens de paiement acceptés (paramètres de l'établissement).</summary>
    public string[] PaymentMeans { get; private set; } = [];

    /// <summary>Badge « vérifié » (RG-026).</summary>
    public bool Verified { get; private set; }

    /// <summary>Publiée (RG-020) : toujours vrai, une ligne non publiable n'existe pas.</summary>
    public bool Published { get; private set; }

    /// <summary>Prochaine disponibilité (D1), ou <see langword="null"/>.</summary>
    public DateTime? NextAvailableAt { get; private set; }

    /// <summary>Fin de sponsorisation (H4) : toujours <see langword="null"/>.</summary>
    public DateTime? SponsoredUntil { get; private set; }

    /// <summary>Instant du dernier recalcul (UTC).</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Crée une ligne de projection.</summary>
    internal static SearchEntry Create(
        string kind, Guid targetId, Site site, Establishment establishment, string displayName, string searchText, IEnumerable<string> specialtyCodes, string? professionCode, string? gender,
        int? feeMinXof, bool acceptsCmu, IEnumerable<string> paymentMeans, DateTime? nextAvailableAt, DateTime now) =>
        new()
        {
            Kind = kind,
            TargetId = targetId,
            SiteId = site.Id,
            EstablishmentId = establishment.Id,
            EstablishmentName = establishment.Name,
            EstablishmentKind = establishment.Kind,
            DisplayName = displayName,
            NameNormalized = TextNormalizer.Normalize(displayName),
            SearchText = TextNormalizer.Normalize(searchText),
            SpecialtyCodes = specialtyCodes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
            ProfessionCode = professionCode,
            Gender = gender,
            CommuneCode = site.CommuneCode,
            NeighbourhoodCode = site.NeighbourhoodCode,
            SiteName = site.Name,
            AddressLine = site.AddressLine,
            Landmark = site.Landmark,
            OpeningHoursJson = site.OpeningHoursJson,
            Latitude = site.Latitude,
            Longitude = site.Longitude,
            FeeMinXof = feeMinXof,
            AcceptsCmu = acceptsCmu,
            Modes = [SearchKinds.InPerson],
            PaymentMeans = paymentMeans.ToArray(),
            Verified = true,
            Published = true,
            NextAvailableAt = nextAvailableAt,
            UpdatedAt = now
        };
}
