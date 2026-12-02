using FluentValidation;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Patient.Application.Queries.GetPatients;

/// <summary>
/// Validateur de <c>GetPatientsQuery</c>.
/// </summary>
public sealed class GetPatientsQueryValidator : AbstractValidator<GetPatientsQuery>
{
    public GetPatientsQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, PaginationDefaults.MaxPageSize)
            .WithMessage($"Page size must be between 1 and {PaginationDefaults.MaxPageSize}.");
    }
}
