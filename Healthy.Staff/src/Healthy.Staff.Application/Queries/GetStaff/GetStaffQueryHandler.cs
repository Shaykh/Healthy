using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetStaff;

/// <summary>
/// Handler for getting a list of staff members.
/// </summary>
public sealed class GetStaffQueryHandler(IStaffRepository repository) : IQueryHandler<GetStaffQuery, Result<PagedResult<StaffResponse>>>
{
    public async Task<Result<PagedResult<StaffResponse>>> Handle(GetStaffQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(request.Search, request.StaffType, request.Role, request.Page, request.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<StaffResponse>>(result.Error);

        var staffList = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.Search, request.StaffType, request.Role, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : staffList.Count;

        var items = staffList.Select(s => s.ToResponse()).ToList();
        var response = PagedResult<StaffResponse>.Create(items, request.Page, request.PageSize, totalCount);

        return Result.Success(response);
    }
}
