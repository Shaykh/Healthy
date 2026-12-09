using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>Site (lieu d'exercice) d'un établissement. La position est facultative : la commune seule est acceptée (US-008 critère 2, RG-012).</summary>
public sealed class Site : Entity, IEstablishmentScoped
{
    private Site()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Nom du site.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Code de la commune (référentiel <c>communes</c>).</summary>
    public string CommuneCode { get; private set; } = string.Empty;

    /// <summary>Code du quartier (référentiel <c>neighbourhoods</c>), facultatif.</summary>
    public string? NeighbourhoodCode { get; private set; }

    /// <summary>Adresse, facultative.</summary>
    public string? AddressLine { get; private set; }

    /// <summary>Point de repère (GEO-002), facultatif.</summary>
    public string? Landmark { get; private set; }

    /// <summary>Latitude WGS 84, ou <see langword="null"/> si la position est inconnue.</summary>
    public double? Latitude { get; private set; }

    /// <summary>Longitude WGS 84, ou <see langword="null"/> si la position est inconnue.</summary>
    public double? Longitude { get; private set; }

    /// <summary>Horaires d'ouverture (JSON libre du contrat), facultatifs.</summary>
    public string? OpeningHoursJson { get; private set; }

    /// <summary>
    /// Site complet au sens de RG-012 : commune, adresse ou point de repère, horaires. La position n'est pas exigée (commune seule acceptée).
    /// </summary>
    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(CommuneCode)
        && (!string.IsNullOrWhiteSpace(AddressLine) || !string.IsNullOrWhiteSpace(Landmark))
        && !string.IsNullOrWhiteSpace(OpeningHoursJson);

    /// <summary>Crée un site ; seuls le nom et la commune sont obligatoires, la latitude et la longitude vont ensemble.</summary>
    public static Result<Site> Create(
        Guid establishmentId, string name, string communeCode, string? neighbourhoodCode, string? addressLine, string? landmark,
        double? latitude, double? longitude, string? openingHoursJson)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure<Site>(DirectoryErrors.InvalidSite("The site name is required."));
        if (string.IsNullOrWhiteSpace(communeCode))
            return Result.Failure<Site>(DirectoryErrors.InvalidSite("The commune is required."));
        if (latitude.HasValue != longitude.HasValue)
            return Result.Failure<Site>(DirectoryErrors.InvalidSite("Latitude and longitude must be given together."));
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return Result.Failure<Site>(DirectoryErrors.InvalidSite("The position is out of range."));

        return Result.Success(new Site
        {
            EstablishmentId = establishmentId,
            Name = name.Trim(),
            CommuneCode = communeCode.Trim(),
            NeighbourhoodCode = Clean(neighbourhoodCode),
            AddressLine = Clean(addressLine),
            Landmark = Clean(landmark),
            Latitude = latitude,
            Longitude = longitude,
            OpeningHoursJson = Clean(openingHoursJson)
        });
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
