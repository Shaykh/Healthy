using FluentValidation;

namespace Healthy.Directory.Application.Queries.AdminSearchEstablishments;

/// <summary>Validateur de <see cref="AdminSearchEstablishmentsQuery"/> : 2 à 100 caractères après rognage (R2).</summary>
public sealed class AdminSearchEstablishmentsQueryValidator : AbstractValidator<AdminSearchEstablishmentsQuery>
{
    /// <summary>Longueur minimale du texte recherché, après rognage.</summary>
    public const int MinLength = 2;

    /// <summary>Longueur maximale du texte recherché, après rognage.</summary>
    public const int MaxLength = 100;

    public AdminSearchEstablishmentsQueryValidator()
    {
        RuleFor(x => x.Term)
            .NotNull()
            .Must(term => term is not null && term.Trim().Length >= MinLength)
            .WithMessage($"'q' must contain at least {MinLength} characters.")
            .Must(term => term is null || term.Trim().Length <= MaxLength)
            .WithMessage($"'q' must contain at most {MaxLength} characters.");
    }
}
