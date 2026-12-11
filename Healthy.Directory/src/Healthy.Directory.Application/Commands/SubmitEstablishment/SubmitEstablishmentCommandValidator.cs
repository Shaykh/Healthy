using FluentValidation;

namespace Healthy.Directory.Application.Commands.SubmitEstablishment;

/// <summary>Validateur de <see cref="SubmitEstablishmentCommand"/>.</summary>
public sealed class SubmitEstablishmentCommandValidator : AbstractValidator<SubmitEstablishmentCommand>
{
    public SubmitEstablishmentCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
