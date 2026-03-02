using Healthy.Notification.Application.DTOs;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetNotificationById;

/// <summary>
/// Query to get a single notification by id.
/// </summary>
public sealed record GetNotificationByIdQuery(Guid Id) : IQuery<Result<NotificationResponse>>;
