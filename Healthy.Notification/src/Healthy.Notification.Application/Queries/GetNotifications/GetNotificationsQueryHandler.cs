using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Mappings;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Notification.Domain.Repositories;

namespace Healthy.Notification.Application.Queries.GetNotifications;

/// <summary>
/// Handler for getting a paginated list of notifications.
/// </summary>
public sealed class GetNotificationsQueryHandler(INotificationRepository repository)
    : IQueryHandler<GetNotificationsQuery, Result<PagedResult<NotificationResponse>>>
{
    public async Task<Result<PagedResult<NotificationResponse>>> Handle(GetNotificationsQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByTargetAsync(
            request.TargetId,
            request.TargetType,
            request.Type,
            request.UnreadOnly,
            request.Page,
            request.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<NotificationResponse>>(result.Error);

        var totalResult = await repository.GetTotalCountByTargetAsync(
            request.TargetId,
            request.TargetType,
            request.Type,
            request.UnreadOnly,
            cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : result.Value.Count();

        var items = result.Value.Select(n => n.ToResponse()).ToList();
        var response = PagedResult<NotificationResponse>.Create(items, request.Page, request.PageSize, totalCount);

        return Result.Success(response);
    }
}
