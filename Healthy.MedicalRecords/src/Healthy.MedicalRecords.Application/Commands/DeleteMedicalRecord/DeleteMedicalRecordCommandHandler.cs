using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;

public sealed class DeleteMedicalRecordCommandHandler(IMedicalRecordRepository repository, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteMedicalRecordCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteMedicalRecordCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.RecordId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var deleteResult = await repository.DeleteAsync(getResult.Value, cancellationToken);
        if (deleteResult.IsFailure)
            return deleteResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
