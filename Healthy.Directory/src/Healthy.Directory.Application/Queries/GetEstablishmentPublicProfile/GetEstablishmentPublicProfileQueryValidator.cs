using FluentValidation;

namespace Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;

/// <summary>Validateur de <see cref="GetEstablishmentPublicProfileQuery"/>.</summary>
public sealed class GetEstablishmentPublicProfileQueryValidator : AbstractValidator<GetEstablishmentPublicProfileQuery>
{
    public GetEstablishmentPublicProfileQueryValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
