using FluentValidation;
using Healthy.Compliance.Domain;

namespace Healthy.Compliance.Application.Commands.GrantConsent;

/// <summary>Valide la forme de la commande ; la version est comparée à celle en vigueur par le handler (code d'erreur dédié).</summary>
public sealed class GrantConsentCommandValidator : AbstractValidator<GrantConsentCommand>
{
    /// <summary>Initialise les règles.</summary>
    public GrantConsentCommandValidator()
    {
        RuleFor(c => c.Kind).Must(ConsentKinds.IsKnown).WithMessage("The consent kind is not supported.");
        RuleFor(c => c.Version).NotEmpty().MaximumLength(32);
    }
}
