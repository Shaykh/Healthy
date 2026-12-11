using FluentValidation;

namespace Healthy.Directory.Application.Queries.GetEstablishmentSettings;

/// <summary>Validateur de <see cref="GetEstablishmentSettingsQuery"/>.</summary>
public sealed class GetEstablishmentSettingsQueryValidator : AbstractValidator<GetEstablishmentSettingsQuery>
{
    public GetEstablishmentSettingsQueryValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
