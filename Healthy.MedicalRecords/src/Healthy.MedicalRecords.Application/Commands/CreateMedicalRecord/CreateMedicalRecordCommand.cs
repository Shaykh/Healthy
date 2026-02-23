using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;

public sealed record CreateMedicalRecordCommand(
    Guid PatientId,
    string RecordType,
    string Title,
    string Content,
    DateTime RecordDate) : ICommand<Result<MedicalRecordResponse>>;
