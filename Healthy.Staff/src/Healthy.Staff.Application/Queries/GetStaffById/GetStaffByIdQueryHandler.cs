using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetStaffById;

/// <summary>
/// Handler de la requête d'obtention d'un membre du personnel par son identifiant.
/// </summary>
public sealed class GetStaffByIdQueryHandler(IStaffRepository repository) : IQueryHandler<GetStaffByIdQuery, Result<StaffResponse>>
{
    public async Task<Result<StaffResponse>> HandleAsync(GetStaffByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.StaffId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<StaffResponse>(result.Error);

        return Result.Success(result.Value!.ToResponse());
    }
}
