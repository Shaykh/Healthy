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
    /// <summary>Index unique d'idempotence sur <c>PatientId</c>, filtré sur le type Registration (créé par la tâche 8 de l'itération 02).</summary>
    private const string RegistrationIndexName = "IX_MedicalRecords_PatientId_Registration_Unique";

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

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException ex)
        {
            // D8, D9 : l'index d'idempotence « un dossier Registration par patient » signale un doublon concurrent ;
            // toute autre contrainte est un conflit transitoire, réessayé par le consommateur.
            return Result.Failure<MedicalRecordResponse>(ex.ConstraintName == RegistrationIndexName
                ? Error.Duplicate("A registration record already exists for this patient.")
                : Error.Conflict($"Medical record could not be created because of a uniqueness conflict ({ex.ConstraintName ?? "unknown"})."));
        }

        return Result.Success(record.ToResponse());
    }
}
