using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;

namespace Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;

public sealed class DeleteMedicalRecordCommandHandler(IMedicalRecordRepository repository)
    : ICommandHandler<DeleteMedicalRecordCommand, Result>
{
    public async Task<Result> Handle(DeleteMedicalRecordCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.RecordId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        return await repository.DeleteAsync(getResult.Value, cancellationToken);
    }
}
