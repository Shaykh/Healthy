using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Mappings;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetNotificationById;

/// <summary>
/// Handler for getting a notification by id.
/// </summary>
public sealed class GetNotificationByIdQueryHandler(INotificationRepository repository)
    : IQueryHandler<GetNotificationByIdQuery, Result<NotificationResponse>>
{
    public async Task<Result<NotificationResponse>> HandleAsync(GetNotificationByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.Id, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<NotificationResponse>(result.Error);
        return Result.Success(result.Value.ToResponse());
    }
}
