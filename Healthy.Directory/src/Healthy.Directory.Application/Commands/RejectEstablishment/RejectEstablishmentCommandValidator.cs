using FluentValidation;

namespace Healthy.Directory.Application.Commands.RejectEstablishment;

/// <summary>
/// Validateur de <see cref="RejectEstablishmentCommand"/> : le motif obligatoire est contrôlé par le domaine, pour répondre le code stable
/// <c>verification.reason_required</c> (le décorateur de validation ne renvoie que <c>common.validation</c>).
/// </summary>
public sealed class RejectEstablishmentCommandValidator : AbstractValidator<RejectEstablishmentCommand>
{
    public RejectEstablishmentCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}
