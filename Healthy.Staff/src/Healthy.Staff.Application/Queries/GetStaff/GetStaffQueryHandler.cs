using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetStaff;

/// <summary>
/// Handler de la requête d'obtention d'une liste de membres du personnel.
/// </summary>
public sealed class GetStaffQueryHandler(IStaffRepository repository) : IQueryHandler<GetStaffQuery, Result<PagedResult<StaffResponse>>>
{
    public async Task<Result<PagedResult<StaffResponse>>> HandleAsync(GetStaffQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(query.Search, query.StaffType, query.Role, query.Page, query.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<StaffResponse>>(result.Error);

        var staffList = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(query.Search, query.StaffType, query.Role, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : staffList.Count;

        var items = staffList.Select(s => s.ToResponse()).ToList();
        var response = PagedResult<StaffResponse>.Create(items, query.Page, query.PageSize, totalCount);

        return Result.Success(response);
    }
}
