using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;

namespace Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;

public sealed record DeleteMedicalRecordCommand(Guid RecordId) : ICommand<Result>;
