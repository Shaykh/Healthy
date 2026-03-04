using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.MedicalRecords.Domain.Repositories;

namespace Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;

public sealed class UpdateMedicalRecordCommandHandler(
    IMedicalRecordRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateMedicalRecordCommand, Result<MedicalRecordResponse>>
{
    public async Task<Result<MedicalRecordResponse>> Handle(UpdateMedicalRecordCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.RecordId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<MedicalRecordResponse>(getResult.Error);

        var record = getResult.Value;
        var updateResult = record.Update(request.Title, request.Content, request.RecordDate);
        if (updateResult.IsFailure)
            return Result.Failure<MedicalRecordResponse>(updateResult.Error);

        var saveResult = await repository.UpdateAsync(record, cancellationToken);
        if (saveResult.IsFailure)
            return Result.Failure<MedicalRecordResponse>(saveResult.Error);

        await eventDispatcher.DispatchAsync(record.DomainEvents, cancellationToken);
        record.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.ToResponse());
    }
}
