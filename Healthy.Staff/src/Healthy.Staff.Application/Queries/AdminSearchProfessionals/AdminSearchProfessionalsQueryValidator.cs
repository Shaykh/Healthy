using FluentValidation;

namespace Healthy.Staff.Application.Queries.AdminSearchProfessionals;

/// <summary>Validateur de <see cref="AdminSearchProfessionalsQuery"/> : 2 à 100 caractères après rognage (R1).</summary>
public sealed class AdminSearchProfessionalsQueryValidator : AbstractValidator<AdminSearchProfessionalsQuery>
{
    /// <summary>Longueur minimale du texte recherché, après rognage.</summary>
    public const int MinLength = 2;

    /// <summary>Longueur maximale du texte recherché, après rognage.</summary>
    public const int MaxLength = 100;

    public AdminSearchProfessionalsQueryValidator()
    {
        RuleFor(x => x.Term)
            .NotNull()
            .Must(term => term is not null && term.Trim().Length >= MinLength)
            .WithMessage($"'q' must contain at least {MinLength} characters.")
            .Must(term => term is null || term.Trim().Length <= MaxLength)
            .WithMessage($"'q' must contain at most {MaxLength} characters.");
    }
}
