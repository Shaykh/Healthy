using FluentValidation;

namespace Healthy.Directory.Application.Queries.ListPendingEstablishmentVerifications;

/// <summary>Validateur de <see cref="ListPendingEstablishmentVerificationsQuery"/> (bornes de <c>Page</c> et <c>PageSize</c> du contrat).</summary>
public sealed class ListPendingEstablishmentVerificationsQueryValidator : AbstractValidator<ListPendingEstablishmentVerificationsQuery>
{
    public ListPendingEstablishmentVerificationsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
