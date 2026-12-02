using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetPatients;

/// <summary>
/// Handler de la requête d'obtention d'une liste paginée de patients.
/// </summary>
public sealed class GetPatientsQueryHandler(IPatientRepository repository) : IQueryHandler<GetPatientsQuery, Result<PagedResult<PatientResponse>>>
{
    public async Task<Result<PagedResult<PatientResponse>>> HandleAsync(GetPatientsQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(query.Search, query.Page, query.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<PatientResponse>>(result.Error);

        var patients = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(query.Search, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : patients.Count;

        var items = patients.Select(p => p.ToResponse()).ToList();
        var response = PagedResult<PatientResponse>.Create(items, query.Page, query.PageSize, totalCount);

        return Result.Success(response);
    }
}
