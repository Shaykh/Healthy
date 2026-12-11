using FluentValidation;

namespace Healthy.Directory.Application.Commands.AddSite;

/// <summary>Validateur de <see cref="AddSiteCommand"/>.</summary>
public sealed class AddSiteCommandValidator : AbstractValidator<AddSiteCommand>
{
    public AddSiteCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CommuneCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.NeighbourhoodCode).MaximumLength(100);
        RuleFor(x => x.AddressLine).MaximumLength(300);
        RuleFor(x => x.Landmark).MaximumLength(300);
    }
}
