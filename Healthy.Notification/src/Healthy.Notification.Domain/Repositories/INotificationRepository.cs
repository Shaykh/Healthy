using Healthy.Shared.Domain.Common;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Domain.Repositories;

/// <summary>
/// Repository interface for notifications.
/// </summary>
public interface INotificationRepository
{
    Task<Result<NotificationEntity>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<IEnumerable<NotificationEntity>>> GetByTargetAsync(
        Guid targetId,
        string? targetType = null,
        string? type = null,
        bool? unreadOnly = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<Result<int>> GetTotalCountByTargetAsync(
        Guid targetId,
        string? targetType = null,
        string? type = null,
        bool? unreadOnly = null,
        CancellationToken cancellationToken = default);

    Task<Result> AddAsync(NotificationEntity notification, CancellationToken cancellationToken = default);

    Task<Result> UpdateAsync(NotificationEntity notification, CancellationToken cancellationToken = default);
}
