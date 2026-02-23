using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;

public sealed record GetMedicalRecordByIdQuery(Guid RecordId) : IQuery<Result<MedicalRecordResponse>>;
