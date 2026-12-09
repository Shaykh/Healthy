using FluentValidation;

namespace Healthy.Staff.Application.Queries.GetInvitation;

/// <summary>Validateur de <see cref="GetInvitationQuery"/>.</summary>
public sealed class GetInvitationQueryValidator : AbstractValidator<GetInvitationQuery>
{
    public GetInvitationQueryValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
    }
}
