using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Mappings;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Notification.Domain.Repositories;

namespace Healthy.Notification.Application.Queries.GetNotificationById;

/// <summary>
/// Handler for getting a notification by id.
/// </summary>
public sealed class GetNotificationByIdQueryHandler(INotificationRepository repository)
    : IQueryHandler<GetNotificationByIdQuery, Result<NotificationResponse>>
{
    public async Task<Result<NotificationResponse>> Handle(GetNotificationByIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<NotificationResponse>(result.Error);
        return Result.Success(result.Value.ToResponse());
    }
}
