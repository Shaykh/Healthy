using FluentValidation;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Notification.Application.Queries.GetNotifications;

/// <summary>
/// Validateur de <c>GetNotificationsQuery</c>.
/// </summary>
public sealed class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
{
    public GetNotificationsQueryValidator()
    {
        RuleFor(x => x.TargetId)
            .NotEmpty()
            .WithMessage("TargetId is required.");

        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, PaginationDefaults.MaxPageSize)
            .WithMessage($"Page size must be between 1 and {PaginationDefaults.MaxPageSize}.");
    }
}
