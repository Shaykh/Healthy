using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;

public sealed class GetMedicalRecordsByPatientIdQueryHandler(IMedicalRecordRepository repository)
    : IQueryHandler<GetMedicalRecordsByPatientIdQuery, Result<MedicalRecordListResponse>>
{
    public async Task<Result<MedicalRecordListResponse>> Handle(GetMedicalRecordsByPatientIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByPatientIdAsync(
            request.PatientId,
            request.RecordType,
            request.Page,
            request.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<MedicalRecordListResponse>(result.Error);

        var totalResult = await repository.GetTotalCountByPatientIdAsync(request.PatientId, request.RecordType, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : result.Value.Count();

        var response = new MedicalRecordListResponse
        {
            Items = result.Value.Select(r => r.ToResponse()).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result.Success(response);
    }
}
