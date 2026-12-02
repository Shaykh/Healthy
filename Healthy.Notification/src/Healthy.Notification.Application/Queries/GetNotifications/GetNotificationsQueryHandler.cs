using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Mappings;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetNotifications;

/// <summary>
/// Handler de la requête d'obtention d'une liste paginée de notifications.
/// </summary>
public sealed class GetNotificationsQueryHandler(INotificationRepository repository)
    : IQueryHandler<GetNotificationsQuery, Result<PagedResult<NotificationResponse>>>
{
    public async Task<Result<PagedResult<NotificationResponse>>> HandleAsync(GetNotificationsQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByTargetAsync(
            query.TargetId,
            query.TargetType,
            query.Type,
            query.UnreadOnly,
            query.Page,
            query.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<NotificationResponse>>(result.Error);

        var totalResult = await repository.GetTotalCountByTargetAsync(
            query.TargetId,
            query.TargetType,
            query.Type,
            query.UnreadOnly,
            cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : result.Value.Count();

        var items = result.Value.Select(n => n.ToResponse()).ToList();
        var response = PagedResult<NotificationResponse>.Create(items, query.Page, query.PageSize, totalCount);

        return Result.Success(response);
    }
}
