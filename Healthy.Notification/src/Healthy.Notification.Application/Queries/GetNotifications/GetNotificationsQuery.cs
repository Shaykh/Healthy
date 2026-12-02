using Healthy.Notification.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetNotifications;

/// <summary>
/// Requête d'obtention des notifications d'une cible, avec des filtres facultatifs et une pagination.
/// </summary>
public sealed record GetNotificationsQuery(
    Guid TargetId,
    string? TargetType = null,
    string? Type = null,
    bool? UnreadOnly = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<NotificationResponse>>>;
