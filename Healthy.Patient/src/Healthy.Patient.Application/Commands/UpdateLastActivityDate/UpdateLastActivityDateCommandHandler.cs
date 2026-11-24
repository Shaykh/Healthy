using Healthy.Shared.Application.Cqrs;
using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Patient.Application.Commands.UpdateLastActivityDate;

/// <summary>
/// Handler for updating a patient's last activity date.
/// </summary>
public sealed class UpdateLastActivityDateCommandHandler(IPatientRepository repository, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateLastActivityDateCommand, Result<PatientResponse>>
{
    public async Task<Result<PatientResponse>> HandleAsync(UpdateLastActivityDateCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.PatientId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<PatientResponse>(getResult.Error);

        var patient = getResult.Value;
        patient.UpdateLastActivityDate();

        var saveResult = await repository.UpdateAsync(patient, cancellationToken);
        if (saveResult.IsFailure)
            return Result.Failure<PatientResponse>(saveResult.Error);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(patient.ToResponse());
    }
}
