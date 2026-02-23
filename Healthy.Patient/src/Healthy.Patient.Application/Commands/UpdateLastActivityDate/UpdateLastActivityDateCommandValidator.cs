using FluentValidation;

namespace Healthy.Patient.Application.Commands.UpdateLastActivityDate;

/// <summary>
/// Validator for UpdateLastActivityDateCommand.
/// </summary>
public sealed class UpdateLastActivityDateCommandValidator : AbstractValidator<UpdateLastActivityDateCommand>
{
    public UpdateLastActivityDateCommandValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");
    }
}
