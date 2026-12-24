using Healthy.Shared.Domain.Common;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Domain.Repositories;

/// <summary>
/// Repository des notifications.
/// </summary>
public interface INotificationRepository
{
    Task<Result> AddAsync(NotificationEntity notification, CancellationToken cancellationToken = default);
}
