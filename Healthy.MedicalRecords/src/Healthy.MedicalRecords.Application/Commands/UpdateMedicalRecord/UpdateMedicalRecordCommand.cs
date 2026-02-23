using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;

public sealed record UpdateMedicalRecordCommand(
    Guid RecordId,
    string Title,
    string Content,
    DateTime RecordDate) : ICommand<Result<MedicalRecordResponse>>;
