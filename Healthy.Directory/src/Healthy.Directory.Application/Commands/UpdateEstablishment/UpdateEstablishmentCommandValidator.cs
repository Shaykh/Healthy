using FluentValidation;

namespace Healthy.Directory.Application.Commands.UpdateEstablishment;

/// <summary>Validateur de <see cref="UpdateEstablishmentCommand"/>.</summary>
public sealed class UpdateEstablishmentCommandValidator : AbstractValidator<UpdateEstablishmentCommand>
{
    public UpdateEstablishmentCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(50);
        RuleFor(x => x.LegalId).MaximumLength(100);
        RuleFor(x => x.Phone).MaximumLength(50);
    }
}
