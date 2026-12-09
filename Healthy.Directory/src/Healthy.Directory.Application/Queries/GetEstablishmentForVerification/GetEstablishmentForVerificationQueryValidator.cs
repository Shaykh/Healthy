using FluentValidation;

namespace Healthy.Directory.Application.Queries.GetEstablishmentForVerification;

/// <summary>Validateur de <see cref="GetEstablishmentForVerificationQuery"/>.</summary>
public sealed class GetEstablishmentForVerificationQueryValidator : AbstractValidator<GetEstablishmentForVerificationQuery>
{
    public GetEstablishmentForVerificationQueryValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
