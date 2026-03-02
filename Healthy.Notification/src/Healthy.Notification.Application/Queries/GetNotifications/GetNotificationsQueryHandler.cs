using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Mappings;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Notification.Domain.Repositories;

namespace Healthy.Notification.Application.Queries.GetNotifications;

/// <summary>
/// Handler for getting a paginated list of notifications.
/// </summary>
public sealed class GetNotificationsQueryHandler(INotificationRepository repository)
    : IQueryHandler<GetNotificationsQuery, Result<NotificationListResponse>>
{
    public async Task<Result<NotificationListResponse>> Handle(GetNotificationsQuery request, CancellationToken cancellationToken)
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
            return Result.Failure<NotificationListResponse>(result.Error);

        var totalResult = await repository.GetTotalCountByTargetAsync(
            request.TargetId,
            request.TargetType,
            request.Type,
            request.UnreadOnly,
            cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : result.Value.Count();

        var response = new NotificationListResponse
        {
            Items = result.Value.Select(n => n.ToResponse()).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result.Success(response);
    }
}
