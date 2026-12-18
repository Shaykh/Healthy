using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.SearchDirectory;

/// <summary>
/// Recherche publique de l'annuaire (US-020 à US-022). Valide la requête (<c>directory.invalid_search</c>), normalise le texte (RG-023), puis lit une page de la
/// projection : résultats regroupés par praticien, 20 par page (RG-027). La distance n'est renvoyée qu'avec une position, la position du site retenu seulement s'il en a une ; <c>sponsored</c> est toujours faux (H4).
/// </summary>
public sealed class SearchDirectoryQueryHandler(IDirectorySearchReader reader) : IQueryHandler<SearchDirectoryQuery, Result<PagedDirectoryResponse>>
{
    /// <summary>Rayon par défaut (km, RG-022).</summary>
    public const double DefaultRadiusKm = 5;

    /// <summary>Taille de page par défaut (RG-027).</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Taille de page maximale du contrat.</summary>
    public const int MaxPageSize = 100;

    private static readonly HashSet<string> Sorts = new(StringComparer.Ordinal) { "availability", "distance", "fee" };

    public async Task<Result<PagedDirectoryResponse>> HandleAsync(SearchDirectoryQuery query, CancellationToken cancellationToken)
    {
        var invalid = Validate(query);
        if (invalid is not null)
            return Result.Failure<PagedDirectoryResponse>(DirectoryErrors.InvalidSearch(invalid));

        var hasPosition = query.Lat.HasValue && query.Lon.HasValue;
        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? DefaultPageSize;
        var text = TextNormalizer.Normalize(query.Q);
        var criteria = new DirectorySearchCriteria(
            text.Length == 0 ? null : text,
            Clean(query.Specialty),
            Clean(query.Commune)?.ToLowerInvariant(),
            Clean(query.Neighbourhood)?.ToLowerInvariant(),
            query.Lat,
            query.Lon,
            hasPosition ? (query.RadiusKm ?? DefaultRadiusKm) * 1000 : null,
            query.AvailableBefore,
            query.MaxFeeXof,
            query.AcceptsCmu == true,
            Clean(query.Mode),
            Clean(query.Gender),
            Clean(query.Sort) ?? "availability",
            (page - 1) * pageSize,
            pageSize);

        var result = await reader.SearchAsync(criteria, cancellationToken);
        var items = result.Rows.Select(row => new DirectoryEntryResponse(
            row.TargetId,
            row.Kind,
            row.SiteId,
            row.DisplayName,
            row.SpecialtyCodes,
            row.CommuneCode,
            row.NeighbourhoodCode,
            row.Landmark,
            hasPosition && row.DistanceMeters is { } distance ? (int)Math.Round(distance) : null,
            row.FeeMinXof,
            row.AcceptsCmu,
            row.Modes,
            row.Verified,
            false,
            row.NextAvailableAt,
            row.Latitude is { } latitude && row.Longitude is { } longitude ? new GeoPointResponse(latitude, longitude) : null)).ToList();

        return Result.Success(new PagedDirectoryResponse(items, page, pageSize, result.TotalCount));
    }

    private static string? Validate(SearchDirectoryQuery query)
    {
        if (query.Lat.HasValue != query.Lon.HasValue)
            return "The position needs both lat and lon.";
        if (query.Lat is < -90 or > 90 || query.Lon is < -180 or > 180)
            return "The position is out of range.";
        if (query.RadiusKm is < 1 or > 50)
            return "radiusKm must be between 1 and 50.";
        if (query.MaxFeeXof is < 0)
            return "maxFeeXof must not be negative.";
        if (query.Page is < 1)
            return "page must be at least 1.";
        if (query.PageSize is < 1 or > MaxPageSize)
            return $"pageSize must be between 1 and {MaxPageSize}.";
        if (Clean(query.Sort) is { } sort && !Sorts.Contains(sort))
            return "sort must be availability, distance or fee.";
        if (Clean(query.Sort) == "distance" && !(query.Lat.HasValue && query.Lon.HasValue))
            return "sort=distance needs lat and lon.";
        if (Clean(query.Mode) is { } mode && !SearchKinds.Modes.Contains(mode))
            return "mode must be in_person, teleconsultation or home_visit.";
        if (Clean(query.Gender) is { } gender && !SearchKinds.Genders.Contains(gender))
            return "gender must be female or male.";
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
