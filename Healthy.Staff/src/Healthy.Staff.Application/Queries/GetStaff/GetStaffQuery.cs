using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Queries.GetStaff;

/// <summary>
/// Query to get a paginated list of staff with optional search, staff type and role filters.
/// </summary>
public sealed record GetStaffQuery(
    string? Search = null,
    StaffType? StaffType = null,
    string? Role = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<StaffResponse>>>;
