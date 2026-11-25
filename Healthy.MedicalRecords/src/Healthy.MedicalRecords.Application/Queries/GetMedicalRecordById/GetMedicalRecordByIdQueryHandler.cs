using Healthy.Shared.Application.Cqrs;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;

public sealed class GetMedicalRecordByIdQueryHandler(IMedicalRecordRepository repository)
    : IQueryHandler<GetMedicalRecordByIdQuery, Result<MedicalRecordResponse>>
{
    public async Task<Result<MedicalRecordResponse>> HandleAsync(GetMedicalRecordByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.RecordId, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<MedicalRecordResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
