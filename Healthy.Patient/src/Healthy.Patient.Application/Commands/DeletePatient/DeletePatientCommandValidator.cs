using FluentValidation;

namespace Healthy.Patient.Application.Commands.DeletePatient;

/// <summary>
/// Validateur de <c>DeletePatientCommand</c>.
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
