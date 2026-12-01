using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetPatientById;

/// <summary>
/// Handler de la requête d'obtention d'un patient par son identifiant.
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
