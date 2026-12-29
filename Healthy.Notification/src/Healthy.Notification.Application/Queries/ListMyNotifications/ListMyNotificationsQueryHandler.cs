using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.ListMyNotifications;

/// <summary>Liste les notifications du patient connecté (<c>self</c>) ; un compte sans patient n'en a aucune.</summary>
public sealed class ListMyNotificationsQueryHandler(ICurrentUser user, IAppNotificationRepository notifications)
    : IQueryHandler<ListMyNotificationsQuery, Result<PagedAppNotificationsResponse>>
{
    public async Task<Result<PagedAppNotificationsResponse>> HandleAsync(ListMyNotificationsQuery query, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } patientId)
            return Result.Success(new PagedAppNotificationsResponse([], query.Page, query.PageSize, 0, 0));

        var (items, total) = await notifications.ListAsync(patientId, query.Page, query.PageSize, cancellationToken);
        var unread = await notifications.CountUnreadAsync(patientId, cancellationToken);
        return Result.Success(new PagedAppNotificationsResponse(
            [.. items.Select(n => new AppNotificationResponse(n.Id, n.Title, n.Body, n.Kind, n.AppointmentId, n.WaitlistOfferId, n.OccurredAt, n.ReadAt))],
            query.Page, query.PageSize, total, unread));
    }
}
