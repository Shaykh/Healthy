using FluentValidation;

namespace Healthy.Directory.Application.Commands.UpsertReferential;

/// <summary>Validateur de <see cref="UpsertReferentialCommand"/> ; le genre est contrôlé par le domaine (404 pour un genre inconnu).</summary>
public sealed class UpsertReferentialCommandValidator : AbstractValidator<UpsertReferentialCommand>
{
    public UpsertReferentialCommandValidator()
    {
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Label).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ParentCode).MaximumLength(100);
    }
}
