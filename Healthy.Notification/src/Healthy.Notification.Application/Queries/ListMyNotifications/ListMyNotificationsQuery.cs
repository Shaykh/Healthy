using Healthy.Notification.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.ListMyNotifications;

/// <summary>Notifications de l'utilisateur connecté (<c>listMyNotifications</c>).</summary>
public sealed record ListMyNotificationsQuery(int Page, int PageSize) : IQuery<Result<PagedAppNotificationsResponse>>;
