using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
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

    /// <summary>Intercepteur qui simule l'échec de l'enregistrement par une <see cref="DbUpdateException"/> dont la cause est donnée.</summary>
    private sealed class FailingSaveInterceptor(Exception innerException) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("save failed", innerException);
    }

    private static NotificationDbContext CreateFailingContext(Exception innerException)
    {
        var options = new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .AddInterceptors(new FailingSaveInterceptor(innerException))
            .Options;
        return new NotificationDbContext(options);
    }

    private static NotificationEntity NewNotification() =>
        NotificationEntity.Create(Guid.NewGuid(), "Patient", "Title", "Body", "Type", "Source", null);

    [Fact]
    public async Task Given_UniqueViolationOnIdempotencyIndex_When_Adding_Then_ReturnsDuplicate()
    {
        var cause = new PostgresException("duplicate key", "ERROR", "ERROR", "23505",
            constraintName: "IX_Notifications_SourceEventId_TargetId_Type_Unique");
        await using var context = CreateFailingContext(cause);
        var repo = new NotificationRepository(context);

        var result = await repo.AddAsync(NewNotification(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Duplicate);
    }

    [Fact]
    public async Task Given_UniqueViolationOnOtherConstraint_When_Adding_Then_ReturnsInternalNotDuplicate()
    {
        var cause = new PostgresException("duplicate key", "ERROR", "ERROR", "23505", constraintName: "PK_Notifications");
        await using var context = CreateFailingContext(cause);
        var repo = new NotificationRepository(context);

        var result = await repo.AddAsync(NewNotification(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }

    [Fact]
    public async Task Given_DbUpdateExceptionNotUniqueViolation_When_Adding_Then_ReturnsInternalNotConflict()
    {
        var cause = new PostgresException("foreign key violation", "ERROR", "ERROR", "23503");
        await using var context = CreateFailingContext(cause);
        var repo = new NotificationRepository(context);

        var result = await repo.AddAsync(NewNotification(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldNotBe(ErrorCategory.Conflict);
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }
}
