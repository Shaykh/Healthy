using Healthy.Notification.Application.Queries.GetNotifications;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using Xunit;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.Tests;

public sealed class GetNotificationsQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenRepositoryReturnsItems_ReturnsListResponse()
    {
        var targetId = Guid.NewGuid();
        var notification = NotificationEntity.Create(targetId, "Patient", "Title", "Body", "Type", "Source", null);
        var list = new List<NotificationEntity> { notification };
        var repo = new Mock<INotificationRepository>();
        repo.Setup(r => r.GetByTargetAsync(targetId, null, null, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<NotificationEntity>>(list));
        repo.Setup(r => r.GetTotalCountByTargetAsync(targetId, null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        var handler = new GetNotificationsQueryHandler(repo.Object);
        var query = new GetNotificationsQuery(targetId, Page: 1, PageSize: 20);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.Count.ShouldBe(1);
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Items[0].Title.ShouldBe("Title");
    }
}
