using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.SearchDirectory;

/// <summary>
/// Recherche publique (<c>searchDirectory</c>, POL-100, RG-020 à RG-024, RG-027). Les valeurs absentes prennent le défaut du contrat : <c>radiusKm</c> 5 (de 1 à 50,
/// appliqué avec <c>lat</c> et <c>lon</c>), <c>sort</c> <c>availability</c>, <c>page</c> 1, <c>pageSize</c> 20.
/// </summary>
public sealed record SearchDirectoryQuery(
    string? Q,
    string? Specialty,
    string? Commune,
    string? Neighbourhood,
    double? Lat,
    double? Lon,
    double? RadiusKm,
    DateTime? AvailableBefore,
    int? MaxFeeXof,
    bool? AcceptsCmu,
    string? Mode,
    string? Gender,
    string? Sort,
    int? Page,
    int? PageSize) : IQuery<Result<PagedDirectoryResponse>>;
