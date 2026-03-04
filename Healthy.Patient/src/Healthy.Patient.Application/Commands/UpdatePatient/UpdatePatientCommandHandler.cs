using Healthy.Shared.Application.Common;
using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;

namespace Healthy.Patient.Application.Commands.UpdatePatient;

/// <summary>
/// Handler for updating a patient.
/// </summary>
public sealed class UpdatePatientCommandHandler(
    IPatientRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdatePatientCommand, Result<PatientResponse>>
{
    public async Task<Result<PatientResponse>> Handle(UpdatePatientCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.PatientId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<PatientResponse>(getResult.Error);

        var patient = getResult.Value;

        var updateResult = patient.Update(
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.Email,
            request.PhoneNumber);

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
