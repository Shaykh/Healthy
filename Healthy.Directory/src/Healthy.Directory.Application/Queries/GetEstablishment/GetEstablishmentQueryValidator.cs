using FluentValidation;

namespace Healthy.Directory.Application.Queries.GetEstablishment;

/// <summary>Validateur de <see cref="GetEstablishmentQuery"/>.</summary>
public sealed class GetEstablishmentQueryValidator : AbstractValidator<GetEstablishmentQuery>
{
    public GetEstablishmentQueryValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
