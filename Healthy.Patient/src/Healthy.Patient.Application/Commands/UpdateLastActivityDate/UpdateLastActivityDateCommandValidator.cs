using FluentValidation;

namespace Healthy.Patient.Application.Commands.UpdateLastActivityDate;

/// <summary>
/// Validateur de <c>UpdateLastActivityDateCommand</c>.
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
