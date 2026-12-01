using FluentValidation;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Staff.Application.Queries.GetStaff;

/// <summary>
/// Validateur de <c>GetStaffQuery</c>.
/// </summary>
public sealed class GetStaffQueryValidator : AbstractValidator<GetStaffQuery>
{
    public GetStaffQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, PaginationDefaults.MaxPageSize)
            .WithMessage($"Page size must be between 1 and {PaginationDefaults.MaxPageSize}.");
    }
}
