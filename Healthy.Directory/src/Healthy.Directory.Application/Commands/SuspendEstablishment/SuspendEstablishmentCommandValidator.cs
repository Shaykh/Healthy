using FluentValidation;

namespace Healthy.Directory.Application.Commands.SuspendEstablishment;

/// <summary>Validateur de <see cref="SuspendEstablishmentCommand"/> ; le motif obligatoire est contrôlé par le domaine (code <c>verification.reason_required</c>).</summary>
public sealed class SuspendEstablishmentCommandValidator : AbstractValidator<SuspendEstablishmentCommand>
{
    public SuspendEstablishmentCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}
