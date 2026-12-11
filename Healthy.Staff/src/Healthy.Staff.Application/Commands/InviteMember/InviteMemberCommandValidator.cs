using FluentValidation;

namespace Healthy.Staff.Application.Commands.InviteMember;

/// <summary>Validateur de <see cref="InviteMemberCommand"/> (forme ; adresse, rôles et RG-011 sont contrôlés par le domaine avec leurs codes stables).</summary>
public sealed class InviteMemberCommandValidator : AbstractValidator<InviteMemberCommand>
{
    public InviteMemberCommandValidator()
    {
        RuleFor(x => x.ProfessionalEmail).MaximumLength(320);
        RuleFor(x => x.Roles).NotNull();
    }
}
