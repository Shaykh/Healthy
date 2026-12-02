using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Commands.UpdatePatient;

/// <summary>
/// Handler de la commande de mise à jour d'un patient.
/// </summary>
public sealed class UpdatePatientCommandHandler(
    IPatientRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdatePatientCommand, Result<PatientResponse>>
{
    public async Task<Result<PatientResponse>> HandleAsync(UpdatePatientCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.PatientId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<PatientResponse>(getResult.Error);

        var patient = getResult.Value;

        var updateResult = patient.Update(
            command.FirstName,
            command.LastName,
            command.DateOfBirth,
            command.Email,
            command.PhoneNumber);

        if (updateResult.IsFailure)
            return Result.Failure<PatientResponse>(updateResult.Error);

        var saveResult = await repository.UpdateAsync(patient, cancellationToken);
        if (saveResult.IsFailure)
            return Result.Failure<PatientResponse>(saveResult.Error);

        await eventDispatcher.DispatchAsync(patient.DomainEvents, cancellationToken);
        patient.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(patient.ToResponse());
    }
}
