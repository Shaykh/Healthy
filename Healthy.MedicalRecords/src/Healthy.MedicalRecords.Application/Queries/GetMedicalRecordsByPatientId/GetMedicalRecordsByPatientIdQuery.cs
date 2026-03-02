using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;

public sealed record GetMedicalRecordsByPatientIdQuery(
    Guid PatientId,
    string? RecordType = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<MedicalRecordResponse>>>;
