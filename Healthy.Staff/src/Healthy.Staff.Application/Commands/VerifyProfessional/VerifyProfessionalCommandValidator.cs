using FluentValidation;

namespace Healthy.Staff.Application.Commands.VerifyProfessional;

/// <summary>Validateur de <see cref="VerifyProfessionalCommand"/>.</summary>
public sealed class VerifyProfessionalCommandValidator : AbstractValidator<VerifyProfessionalCommand>
{
    public VerifyProfessionalCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
    }
}
