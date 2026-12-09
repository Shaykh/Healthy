using FluentValidation;

namespace Healthy.Directory.Application.Commands.CreateEstablishment;

/// <summary>Validateur de <see cref="CreateEstablishmentCommand"/>.</summary>
public sealed class CreateEstablishmentCommandValidator : AbstractValidator<CreateEstablishmentCommand>
{
    public CreateEstablishmentCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(50);
        RuleFor(x => x.LegalId).MaximumLength(100);
        RuleFor(x => x.Phone).MaximumLength(50);
    }
}
