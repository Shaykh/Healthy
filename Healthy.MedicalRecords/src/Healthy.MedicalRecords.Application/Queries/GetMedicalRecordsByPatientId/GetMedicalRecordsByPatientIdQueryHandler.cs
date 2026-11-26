using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;

public sealed class GetMedicalRecordsByPatientIdQueryHandler(IMedicalRecordRepository repository)
    : IQueryHandler<GetMedicalRecordsByPatientIdQuery, Result<PagedResult<MedicalRecordResponse>>>
{
    public async Task<Result<PagedResult<MedicalRecordResponse>>> HandleAsync(GetMedicalRecordsByPatientIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByPatientIdAsync(
            query.PatientId,
            query.RecordType,
            query.Page,
            query.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<MedicalRecordResponse>>(result.Error);

        var totalResult = await repository.GetTotalCountByPatientIdAsync(query.PatientId, query.RecordType, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : result.Value.Count();

        var items = result.Value.Select(r => r.ToResponse()).ToList();
        var response = PagedResult<MedicalRecordResponse>.Create(items, query.Page, query.PageSize, totalCount);

        return Result.Success(response);
    }
}
