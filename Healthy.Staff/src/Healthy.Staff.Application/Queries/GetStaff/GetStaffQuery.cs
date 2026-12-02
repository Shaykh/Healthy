using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Queries.GetStaff;

/// <summary>
/// Requête d'obtention d'une liste paginée de membres du personnel, avec une recherche facultative et des filtres sur le type de personnel et sur le rôle.
/// </summary>
public sealed record GetStaffQuery(
    string? Search = null,
    StaffType? StaffType = null,
    string? Role = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<StaffResponse>>>;
