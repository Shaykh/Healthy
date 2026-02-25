using Healthy.Shared.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Handler for getting a staff member by ID.
/// </summary>
public sealed class GetStaffByIdQueryHandler(IStaffRepository repository) : IQueryHandler<GetStaffByIdQuery, Result<StaffResponse>>
{
    public async Task<Result<StaffResponse>> Handle(GetStaffByIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(request.StaffId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<StaffResponse>(result.Error);

        return Result.Success(result.Value!.ToResponse());
    }
}
