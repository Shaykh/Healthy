using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;

public sealed class GetMedicalRecordByIdQueryHandler(IMedicalRecordRepository repository)
    : IQueryHandler<GetMedicalRecordByIdQuery, Result<MedicalRecordResponse>>
{
    public async Task<Result<MedicalRecordResponse>> Handle(GetMedicalRecordByIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(request.RecordId, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<MedicalRecordResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
