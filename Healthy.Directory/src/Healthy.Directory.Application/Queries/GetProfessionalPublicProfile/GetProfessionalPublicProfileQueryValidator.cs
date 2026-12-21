using FluentValidation;

namespace Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;

/// <summary>Validateur de <see cref="GetProfessionalPublicProfileQuery"/>.</summary>
public sealed class GetProfessionalPublicProfileQueryValidator : AbstractValidator<GetProfessionalPublicProfileQuery>
{
    public GetProfessionalPublicProfileQueryValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
    }
}
