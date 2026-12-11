using FluentValidation;

namespace Healthy.Staff.Application.Commands.AcceptInvitation;

/// <summary>Validateur de <see cref="AcceptInvitationCommand"/>.</summary>
public sealed class AcceptInvitationCommandValidator : AbstractValidator<AcceptInvitationCommand>
{
    public AcceptInvitationCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
    }
}
