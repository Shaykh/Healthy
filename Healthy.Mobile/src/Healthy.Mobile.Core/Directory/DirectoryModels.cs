namespace Healthy.Mobile.Core.Directory;

/// <summary>Nature d'une cible de l'annuaire (<c>DirectoryEntry.kind</c>, <c>FavoriteInput.targetKind</c>).</summary>
public static class DirectoryKinds
{
    /// <summary>Praticien.</summary>
    public const string Professional = "professional";

    /// <summary>Établissement.</summary>
    public const string Establishment = "establishment";
}

/// <summary>Position géographique (WGS 84) d'un lieu.</summary>
public sealed record GeoPosition(double Latitude, double Longitude);

/// <summary>Résultat de recherche (<c>DirectoryEntry</c>) ; <see cref="Position"/> est la position du site retenu, absente tant que le contrat ne l'expose pas.</summary>
public sealed record DirectoryEntryModel(
    string Kind,
    Guid Id,
    Guid? SiteId,
    string DisplayName,
    IReadOnlyList<string> Specialties,
    string? Commune,
    string? Neighbourhood,
    string? Landmark,
    int? DistanceMeters,
    int? FeeMinXof,
    bool AcceptsCmu,
    bool Verified,
    GeoPosition? Position);

/// <summary>Page de résultats de recherche.</summary>
public sealed record DirectorySearchPage(IReadOnlyList<DirectoryEntryModel> Items, int TotalCount, int Page, int PageSize)
{
    /// <summary>Vrai s'il reste des pages après celle-ci.</summary>
    public bool HasMore => Page * PageSize < TotalCount;
}

/// <summary>Lieu d'exercice public (<c>PublicSite</c>).</summary>
public sealed record SiteModel(
    Guid Id,
    Guid? EstablishmentId,
    string? EstablishmentName,
    string Name,
    string? Commune,
    string? Neighbourhood,
    string? AddressLine,
    string? Landmark,
    GeoPosition? Position,
    string? OpeningHours = null)
{
    /// <summary>Vrai si le site a une position (itinéraire et carte possibles) ; sinon l'adresse et le point de repère sont copiés (US-025).</summary>
    public bool HasPosition => Position is not null;
}

/// <summary>Acte d'une fiche (<c>PublicAct</c>) : tarif, acompte (RG-025), réservable en ligne (D10 : seuls ces actes proposent des créneaux).</summary>
public sealed record ActModel(Guid Id, string Label, int? DurationMinutes, int? FeeXof, int? DepositXof, bool CmuCovered, bool OnlineBooking);

/// <summary>Fiche publique d'un praticien (<c>ProfessionalPublicProfile</c>).</summary>
public sealed record ProfessionalProfileModel(
    Guid Id,
    string DisplayName,
    string? Profession,
    string? Gender,
    string? Bio,
    bool Verified,
    int? FeeMinXof,
    IReadOnlyList<string> Specialties,
    IReadOnlyList<ActModel> Acts,
    IReadOnlyList<SiteModel> Sites,
    IReadOnlyList<string> AcceptedPaymentMeans);

/// <summary>Praticien publié d'un établissement.</summary>
public sealed record PractitionerSummaryModel(Guid Id, string DisplayName, IReadOnlyList<string> Specialties, bool Verified);

/// <summary>Fiche publique d'un établissement (<c>EstablishmentPublicProfile</c>).</summary>
public sealed record EstablishmentProfileModel(
    Guid Id,
    string Name,
    string? Kind,
    bool Verified,
    bool AcceptsCmu,
    IReadOnlyList<string> Services,
    IReadOnlyList<SiteModel> Sites,
    IReadOnlyList<PractitionerSummaryModel> Practitioners,
    IReadOnlyList<string> AcceptedPaymentMeans);

/// <summary>Favori du patient (<c>Favorite</c>) ; <see cref="Available"/> faux : la fiche n'est plus publiée (RG-028).</summary>
public sealed record FavoriteModel(Guid Id, string TargetKind, Guid TargetId, string DisplayName, bool Available);

/// <summary>Prestation couverte par la CMU (<c>CoveredService</c>).</summary>
public sealed record CoveredServiceModel(string Code, string Label, double? PatientShareRate);

/// <summary>Catalogue de couverture CMU en vigueur (<c>CoverageCatalog</c>), informatif (hypothèse CMU).</summary>
public sealed record CoverageCatalogModel(
    string? Source,
    DateOnly? ReferenceDate,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<CoveredServiceModel> Services,
    IReadOnlyList<Guid> ConventionedEstablishmentIds);

/// <summary>Entrée d'un référentiel de l'annuaire (spécialité, commune).</summary>
public sealed record ReferentialEntry(string Code, string Label);

/// <summary>Critères d'une recherche (<c>searchDirectory</c>) ; la position et le rayon vont ensemble (RG-022).</summary>
public sealed record SearchCriteria
{
    /// <summary>Taille de page de RG-027.</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Rayon par défaut de RG-022, en kilomètres.</summary>
    public const double DefaultRadiusKm = 5;

    /// <summary>Texte libre (nom, spécialité, établissement).</summary>
    public string? Query { get; init; }

    /// <summary>Code de spécialité.</summary>
    public string? Specialty { get; init; }

    /// <summary>Code de commune.</summary>
    public string? Commune { get; init; }

    /// <summary>Position de la patiente (recherche autour de moi).</summary>
    public GeoPosition? Position { get; init; }

    /// <summary>Rayon en kilomètres (1 à 50), appliqué seulement avec une position.</summary>
    public double RadiusKm { get; init; } = DefaultRadiusKm;

    /// <summary>Filtre « CMU acceptée ».</summary>
    public bool AcceptsCmu { get; init; }

    /// <summary>Tarif maximal en XOF.</summary>
    public int? MaxFeeXof { get; init; }

    /// <summary>Mode de consultation (<c>in_person</c>, <c>teleconsultation</c>, <c>home_visit</c>).</summary>
    public string? Mode { get; init; }

    /// <summary>Genre du praticien (<c>female</c>, <c>male</c>).</summary>
    public string? Gender { get; init; }

    /// <summary>Tri (<c>availability</c>, <c>distance</c>, <c>fee</c>) ; absent : le serveur applique son défaut.</summary>
    public string? Sort { get; init; }

    /// <summary>Numéro de page, à partir de 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Champs demandés, séparés par des virgules (mode « données réduites ») ; absent : tous.</summary>
    public string? Fields { get; init; }
}
