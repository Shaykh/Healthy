using Healthy.Shared.Application.Cqrs;
using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;

namespace Healthy.Patient.Application.Queries.GetPatientById;

/// <summary>
/// Handler for getting a patient by ID.
/// </summary>
public sealed class GetPatientByIdQueryHandler(IPatientRepository repository) : IQueryHandler<GetPatientByIdQuery, Result<PatientResponse>>
{
    public async Task<Result<PatientResponse>> HandleAsync(GetPatientByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.PatientId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PatientResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
