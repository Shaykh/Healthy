using FluentValidation;

namespace Healthy.Staff.Application.Commands.RevokeMembership;

/// <summary>Validateur de <see cref="RevokeMembershipCommand"/>.</summary>
public sealed class RevokeMembershipCommandValidator : AbstractValidator<RevokeMembershipCommand>
{
    public RevokeMembershipCommandValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
    }
}
