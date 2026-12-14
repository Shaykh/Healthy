using FluentValidation;

namespace Healthy.Compliance.Application.Commands.RevokeConsent;

/// <summary>Valide la commande de retrait.</summary>
public sealed class RevokeConsentCommandValidator : AbstractValidator<RevokeConsentCommand>
{
    /// <summary>Initialise les règles.</summary>
    public RevokeConsentCommandValidator() => RuleFor(c => c.ConsentId).NotEmpty();
}
