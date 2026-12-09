using FluentValidation;

namespace Healthy.Directory.Application.Queries.ListSites;

/// <summary>Validateur de <see cref="ListSitesQuery"/>.</summary>
public sealed class ListSitesQueryValidator : AbstractValidator<ListSitesQuery>
{
    public ListSitesQueryValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
    }
}
