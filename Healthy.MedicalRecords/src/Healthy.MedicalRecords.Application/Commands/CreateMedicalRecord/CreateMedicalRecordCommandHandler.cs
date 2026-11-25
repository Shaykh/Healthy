using Healthy.Shared.Application.Cqrs;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.MedicalRecords.Domain.Repositories;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;
using UniqueConstraintViolationException = Healthy.Shared.Application.Common.UniqueConstraintViolationException;

namespace Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;

public sealed class CreateMedicalRecordCommandHandler(
    IMedicalRecordRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>
{
    /// <summary>Index unique d'idempotence sur <c>PatientId</c>, filtré sur le type Registration.</summary>
    private const string RegistrationIndexName = "IX_MedicalRecords_PatientId_Registration_Unique";

    /// <summary>Type de dossier créé à l'enregistrement d'un patient ; la valeur exacte sur laquelle porte l'index unique filtré.</summary>
    private const string RegistrationRecordType = "Registration";

    public async Task<Result<MedicalRecordResponse>> HandleAsync(CreateMedicalRecordCommand command, CancellationToken cancellationToken)
    {
        // REV-02-005 : l'index unique compare exactement « Registration ». Le type est normalisé (casse, espaces) pour qu'une saisie
        // « registration » ne contourne pas la contrainte « un dossier Registration par patient ». Les autres types restent inchangés.
        var recordType = string.Equals(command.RecordType?.Trim(), RegistrationRecordType, StringComparison.OrdinalIgnoreCase)
            ? RegistrationRecordType
            : command.RecordType;

        var createResult = MedicalRecordAggregate.Create(
            command.PatientId,
            recordType!,
            command.Title,
            command.Content,
            command.RecordDate);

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
