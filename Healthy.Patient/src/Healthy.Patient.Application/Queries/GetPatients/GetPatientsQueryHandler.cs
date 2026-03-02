using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;

namespace Healthy.Patient.Application.Queries.GetPatients;

/// <summary>
/// Handler for getting a list of patients.
/// </summary>
public sealed class GetPatientsQueryHandler(IPatientRepository repository) : IQueryHandler<GetPatientsQuery, Result<PagedResult<PatientResponse>>>
{
    public async Task<Result<PagedResult<PatientResponse>>> Handle(GetPatientsQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(request.Search, request.Page, request.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<PatientResponse>>(result.Error);

        var patients = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.Search, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : patients.Count;

        var items = patients.Select(p => p.ToResponse()).ToList();
        var response = PagedResult<PatientResponse>.Create(items, request.Page, request.PageSize, totalCount);

        return Result.Success(response);
    }
}
