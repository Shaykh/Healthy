using Healthy.Shared.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetStaff;

/// <summary>
/// Handler for getting a list of staff members.
/// </summary>
public sealed class GetStaffQueryHandler(IStaffRepository repository) : IQueryHandler<GetStaffQuery, Result<StaffListResponse>>
{
    public async Task<Result<StaffListResponse>> Handle(GetStaffQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(request.Search, request.StaffType, request.Role, request.Page, request.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<StaffListResponse>(result.Error);

        var staffList = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.Search, request.StaffType, request.Role, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : staffList.Count;

        var response = new StaffListResponse
        {
            Items = staffList.Select(s => s.ToResponse()).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result.Success(response);
    }
}
