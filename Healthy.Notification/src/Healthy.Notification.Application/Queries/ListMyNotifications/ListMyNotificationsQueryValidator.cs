using FluentValidation;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Notification.Application.Queries.ListMyNotifications;

/// <summary>Bornes de pagination.</summary>
public sealed class ListMyNotificationsQueryValidator : AbstractValidator<ListMyNotificationsQuery>
{
    public ListMyNotificationsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PaginationDefaults.MaxPageSize);
    }
}
