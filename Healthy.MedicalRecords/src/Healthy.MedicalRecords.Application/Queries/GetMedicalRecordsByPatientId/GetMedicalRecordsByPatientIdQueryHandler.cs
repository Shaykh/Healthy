using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;

public sealed class GetMedicalRecordsByPatientIdQueryHandler(IMedicalRecordRepository repository)
    : IQueryHandler<GetMedicalRecordsByPatientIdQuery, Result<PagedResult<MedicalRecordResponse>>>
{
    public async Task<Result<PagedResult<MedicalRecordResponse>>> Handle(GetMedicalRecordsByPatientIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByPatientIdAsync(
            request.PatientId,
            request.RecordType,
            request.Page,
            request.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<MedicalRecordResponse>>(result.Error);

        var totalResult = await repository.GetTotalCountByPatientIdAsync(request.PatientId, request.RecordType, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : result.Value.Count();

        var items = result.Value.Select(r => r.ToResponse()).ToList();
        var response = PagedResult<MedicalRecordResponse>.Create(items, request.Page, request.PageSize, totalCount);

        return Result.Success(response);
    }
}
