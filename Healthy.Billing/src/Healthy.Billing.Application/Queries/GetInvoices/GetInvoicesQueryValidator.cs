using FluentValidation;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Billing.Application.Queries.GetInvoices;

/// <summary>
/// Validateur de <c>GetInvoicesQuery</c>.
/// </summary>
public sealed class GetInvoicesQueryValidator : AbstractValidator<GetInvoicesQuery>
{
    public GetInvoicesQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, PaginationDefaults.MaxPageSize)
            .WithMessage($"Page size must be between 1 and {PaginationDefaults.MaxPageSize}.");
    }
}
