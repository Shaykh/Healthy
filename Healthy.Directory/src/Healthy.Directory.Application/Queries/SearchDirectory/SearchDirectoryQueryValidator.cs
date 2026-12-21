using FluentValidation;

namespace Healthy.Directory.Application.Queries.SearchDirectory;

/// <summary>
/// Validateur de <see cref="SearchDirectoryQuery"/> : bornes de forme seulement. Les refus du contrat (<c>400</c> <c>directory.invalid_search</c> : rayon, position incomplète,
/// tri par distance sans position, tarif négatif, valeurs hors des listes fermées) sont décidés par le handler, pour porter le code stable du domaine.
/// </summary>
public sealed class SearchDirectoryQueryValidator : AbstractValidator<SearchDirectoryQuery>
{
    public SearchDirectoryQueryValidator()
    {
        RuleFor(x => x.Q).MaximumLength(200);
        RuleFor(x => x.Specialty).MaximumLength(100);
        RuleFor(x => x.Commune).MaximumLength(100);
        RuleFor(x => x.Neighbourhood).MaximumLength(100);
    }
}
