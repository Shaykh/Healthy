using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.MedicalRecords.Domain.Repositories;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;

public sealed class CreateMedicalRecordCommandHandler(
    IMedicalRecordRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>
{
    public async Task<Result<MedicalRecordResponse>> Handle(CreateMedicalRecordCommand request, CancellationToken cancellationToken)
    {
        var createResult = MedicalRecordAggregate.Create(
            request.PatientId,
            request.RecordType,
            request.Title,
            request.Content,
            request.RecordDate);

        if (createResult.IsFailure)
            return Result.Failure<MedicalRecordResponse>(createResult.Error);

        var record = createResult.Value;
        var addResult = await repository.AddAsync(record, cancellationToken);
        if (addResult.IsFailure)
            return Result.Failure<MedicalRecordResponse>(addResult.Error);

        record = addResult.Value;
        await eventDispatcher.DispatchAsync(record.DomainEvents, cancellationToken);
        record.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.ToResponse());
    }
}
