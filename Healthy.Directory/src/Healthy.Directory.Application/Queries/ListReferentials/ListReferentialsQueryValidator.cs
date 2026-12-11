using FluentValidation;

namespace Healthy.Directory.Application.Queries.ListReferentials;

/// <summary>Validateur de <see cref="ListReferentialsQuery"/> ; le genre inconnu est un <c>404</c> décidé par le handler.</summary>
public sealed class ListReferentialsQueryValidator : AbstractValidator<ListReferentialsQuery>
{
    public ListReferentialsQueryValidator()
    {
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(50);
    }
}
