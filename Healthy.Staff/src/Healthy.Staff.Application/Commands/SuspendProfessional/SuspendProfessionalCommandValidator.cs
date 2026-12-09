using FluentValidation;

namespace Healthy.Staff.Application.Commands.SuspendProfessional;

/// <summary>Validateur de <see cref="SuspendProfessionalCommand"/> : forme seulement (le motif obligatoire est contrôlé par le domaine, code <c>verification.reason_required</c>).</summary>
public sealed class SuspendProfessionalCommandValidator : AbstractValidator<SuspendProfessionalCommand>
{
    public SuspendProfessionalCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
