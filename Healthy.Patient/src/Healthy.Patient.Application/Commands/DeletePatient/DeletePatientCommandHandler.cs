using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Patient.Application.Commands.DeletePatient;

/// <summary>
/// Handler for deleting a patient (soft delete).
/// </summary>
public sealed class DeletePatientCommandHandler(
    IPatientRepository repository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeletePatientCommand, Result>
{
    public async Task<Result> HandleAsync(DeletePatientCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.PatientId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var patient = getResult.Value;
        var deleteResult = await repository.DeleteAsync(patient, cancellationToken);
        if (deleteResult.IsFailure)
            return deleteResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
