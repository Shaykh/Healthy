using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Tests;

public sealed class NotificationRepositoryTests
{
    private static NotificationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new NotificationDbContext(options);
    }

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_ReturnsNotification()
    {
        await using var context = CreateContext();
        var repo = new NotificationRepository(context);
        var notification = NotificationEntity.Create(
            Guid.NewGuid(),
            "Patient",
            "Title",
            "Body",
            "Type",
            "Source",
            null);

        var addResult = await repo.AddAsync(notification, CancellationToken.None);
        addResult.IsSuccess.ShouldBeTrue();

        var getResult = await repo.GetByIdAsync(notification.Id, CancellationToken.None);
        getResult.IsSuccess.ShouldBeTrue();
        getResult.Value.Title.ShouldBe("Title");
    }
}
