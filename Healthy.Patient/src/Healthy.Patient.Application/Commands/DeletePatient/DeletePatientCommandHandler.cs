using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;

namespace Healthy.Patient.Application.Commands.DeletePatient;

/// <summary>
/// Handler for deleting a patient (soft delete).
/// </summary>
public sealed class DeletePatientCommandHandler(IPatientRepository repository) : ICommandHandler<DeletePatientCommand, Result>
{
    public async Task<Result> Handle(DeletePatientCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.PatientId, cancellationToken);
        if (getResult.IsFailure)
            return getResult.Error;

        var patient = getResult.Value;
        return await repository.DeleteAsync(patient, cancellationToken);
    }
}
