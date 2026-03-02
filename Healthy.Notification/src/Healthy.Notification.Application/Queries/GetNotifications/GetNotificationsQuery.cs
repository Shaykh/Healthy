using Healthy.Notification.Application.DTOs;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetNotifications;

/// <summary>
/// Query to get notifications for a target with optional filters and pagination.
/// </summary>
public sealed record GetNotificationsQuery(
    Guid TargetId,
    string? TargetType = null,
    string? Type = null,
    bool? UnreadOnly = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<NotificationResponse>>>;
