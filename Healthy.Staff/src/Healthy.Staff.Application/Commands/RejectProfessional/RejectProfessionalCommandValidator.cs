using FluentValidation;

namespace Healthy.Staff.Application.Commands.RejectProfessional;

/// <summary>
/// Validateur de <see cref="RejectProfessionalCommand"/> : forme seulement. L'absence de motif est refusée par le domaine (<c>verification.reason_required</c>) :
/// le décorateur de validation ne renvoie que <c>common.validation</c>.
/// </summary>
public sealed class RejectProfessionalCommandValidator : AbstractValidator<RejectProfessionalCommand>
{
    public RejectProfessionalCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
