using FluentValidation;

namespace Healthy.Patient.Application.Commands.DeletePatient;

/// <summary>
/// Validator for DeletePatientCommand.
/// </summary>
public sealed class DeletePatientCommandValidator : AbstractValidator<DeletePatientCommand>
{
    public DeletePatientCommandValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");
    }
}
