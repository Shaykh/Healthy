using FluentValidation;

namespace Healthy.Directory.Application.Commands.VerifyEstablishment;

/// <summary>Validateur de <see cref="VerifyEstablishmentCommand"/>.</summary>
public sealed class VerifyEstablishmentCommandValidator : AbstractValidator<VerifyEstablishmentCommand>
{
    public VerifyEstablishmentCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
