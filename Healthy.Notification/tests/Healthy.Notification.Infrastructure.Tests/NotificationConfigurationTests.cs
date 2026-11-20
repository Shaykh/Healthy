using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Tests;

public sealed class NotificationConfigurationTests
{
    private static NotificationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void Given_Model_When_Built_Then_IdempotencyIndexIsUniqueAndFilteredOnSourceEventId()
    {
        using var context = CreateContext();

        var entityType = context.Model.FindEntityType(typeof(NotificationEntity))!;
        var index = entityType.GetIndexes().Single(i => i.GetDatabaseName() == "IX_Notifications_SourceEventId_TargetId_Type_Unique");

        index.IsUnique.ShouldBeTrue();
        index.GetFilter().ShouldBe("\"SourceEventId\" IS NOT NULL");
        index.Properties.Select(p => p.Name).ShouldBe(["SourceEventId", "TargetId", "Type"]);
    }

    [Fact]
    public void Given_Model_When_Built_Then_SourceEventIdIsNullable()
    {
        using var context = CreateContext();

        var property = context.Model.FindEntityType(typeof(NotificationEntity))!.FindProperty(nameof(NotificationEntity.SourceEventId));

        property.ShouldNotBeNull();
        property.IsNullable.ShouldBeTrue();
    }

    [Fact]
    public void Given_DbContext_When_Resolved_Then_ItProvidesTheProcessedMessageStoreTable()
    {
        using var context = CreateContext();

        context.ShouldBeAssignableTo<IProcessedMessageStoreDbContext>();
        context.Model.FindEntityType(typeof(ProcessedIntegrationMessage))!.GetTableName().ShouldBe("ProcessedIntegrationMessages");
    }
}
