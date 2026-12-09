using FluentValidation;

namespace Healthy.Staff.Application.Commands.UpdateMemberRoles;

/// <summary>Validateur de <see cref="UpdateMemberRolesCommand"/> (forme ; les rôles sont contrôlés par le domaine).</summary>
public sealed class UpdateMemberRolesCommandValidator : AbstractValidator<UpdateMemberRolesCommand>
{
    public UpdateMemberRolesCommandValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.Roles).NotNull();
    }
}
