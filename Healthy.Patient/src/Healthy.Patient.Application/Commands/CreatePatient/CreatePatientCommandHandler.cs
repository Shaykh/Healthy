using Healthy.Shared.Application.Cqrs;
using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Patient.Application.Commands.CreatePatient;

/// <summary>
/// Handler for creating a new patient.
/// </summary>
public sealed class CreatePatientCommandHandler(
    IPatientRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreatePatientCommand, Result<PatientResponse>>
{
    public async Task<Result<PatientResponse>> HandleAsync(CreatePatientCommand command, CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var nextNumberResult = await repository.GetNextPatientNumberInYearAsync(year, cancellationToken);
        if (nextNumberResult.IsFailure)
            return Result.Failure<PatientResponse>(nextNumberResult.Error);

        var patientNumber = $"PAT-{year}-{nextNumberResult.Value:D5}";

        var createResult = PatientAggregate.Create(
            command.FirstName,
            command.LastName,
            command.DateOfBirth,
            patientNumber,
            command.Email,
            command.PhoneNumber);

        if (createResult.IsFailure)
            return Result.Failure<PatientResponse>(createResult.Error);

        var patient = createResult.Value;

        var existsResult = await repository.ExistsByPatientNumberAsync(patientNumber, null, cancellationToken);
        if (existsResult.IsSuccess && existsResult.Value)
            return Result.Failure<PatientResponse>(Error.Conflict($"Patient number {patientNumber} already exists."));

        var addResult = await repository.AddAsync(patient, cancellationToken);
        if (addResult.IsFailure)
            return Result.Failure<PatientResponse>(addResult.Error);

        patient = addResult.Value;

        await eventDispatcher.DispatchAsync(patient.DomainEvents, cancellationToken);
        patient.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(patient.ToResponse());
    }
}
