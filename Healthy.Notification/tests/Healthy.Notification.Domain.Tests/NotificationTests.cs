using Shouldly;
using Xunit;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Domain.Tests;

public sealed class NotificationTests
{
    [Fact]
    public void Create_WithValidInputs_ReturnsNotification()
    {
        var targetId = Guid.NewGuid();
        var notification = NotificationEntity.Create(
            targetId,
            "Patient",
            "Test Title",
            "Test Body",
            "TestType",
            "TestSource",
            Guid.NewGuid());

        notification.ShouldNotBeNull();
        notification.TargetId.ShouldBe(targetId);
        notification.TargetType.ShouldBe("Patient");
        notification.Title.ShouldBe("Test Title");
        notification.Body.ShouldBe("Test Body");
        notification.Type.ShouldBe("TestType");
        notification.Source.ShouldBe("TestSource");
        notification.ReadAt.ShouldBeNull();
    }

    [Fact]
    public void Given_SourceEventId_When_Creating_Then_ItIsKept()
    {
        var sourceEventId = Guid.NewGuid();

        var notification = NotificationEntity.Create(
            Guid.NewGuid(), "Patient", "Title", "Body", "Type", "Source", null, sourceEventId: sourceEventId);

        notification.SourceEventId.ShouldBe(sourceEventId);
    }

    [Fact]
    public void Given_NoSourceEventId_When_Creating_Then_ItIsNull()
    {
        var notification = NotificationEntity.Create(Guid.NewGuid(), "Patient", "Title", "Body", "Type", "Source", null);

        notification.SourceEventId.ShouldBeNull();
    }

    [Fact]
    public void MarkAsRead_SetsReadAt()
    {
        var notification = NotificationEntity.Create(
            Guid.NewGuid(),
            "Patient",
            "Title",
            "Body",
            "Type",
            "Source",
            null);
        notification.ReadAt.ShouldBeNull();

        notification.MarkAsRead();

        notification.ReadAt.ShouldNotBeNull();
    }
}
