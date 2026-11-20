using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

public sealed class AppointmentRescheduledIntegrationEventHandlerTests
{
    private static readonly Guid AppointmentId = Guid.NewGuid();
    private static readonly Guid PatientId = Guid.NewGuid();
    private static readonly DateTime OldStart = DateTime.UtcNow.AddDays(1);
    private static readonly DateTime OldEnd = OldStart.AddHours(1);
    private static readonly DateTime NewStart = DateTime.UtcNow.AddDays(2);
    private static readonly DateTime NewEnd = NewStart.AddHours(1);
    private static readonly DateTime OccurredOn = DateTime.UtcNow;

    [Fact]
    public async Task HandleAsync_WhenRepositorySucceeds_CreatesNotificationWithExpectedData()
    {
        var repository = new Mock<INotificationRepository>();
        Notification.Domain.Entities.Notification? captured = null;
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification.Domain.Entities.Notification, CancellationToken>((n, _) => captured = n)
            .ReturnsAsync(Result.Success());

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<AppointmentRescheduledIntegrationEventHandler>>();
        var handler = new AppointmentRescheduledIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new AppointmentRescheduledIntegrationEvent
        {
            AppointmentId = AppointmentId,
            PatientId = PatientId,
            OldStartTime = OldStart,
            OldEndTime = OldEnd,
            NewStartTime = NewStart,
            NewEndTime = NewEnd,
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
        captured.ShouldNotBeNull();
        captured.TargetId.ShouldBe(PatientId);
        captured.TargetType.ShouldBe("Patient");
        captured.Title.ShouldBe("Appointment rescheduled");
        captured.Body.ShouldContain(NewStart.ToString("g"));
        captured.Type.ShouldBe("AppointmentRescheduled");
        captured.Source.ShouldBe("Appointment");
        captured.RelatedEntityId.ShouldBe(AppointmentId);
    }

    [Fact]
    public async Task Given_RepositoryReturnsNotFound_When_Handling_Then_ThrowsSoTheMessageIsRetried()
    {
        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("Notification", Guid.Empty)));

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<AppointmentRescheduledIntegrationEventHandler>>();
        var handler = new AppointmentRescheduledIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new AppointmentRescheduledIntegrationEvent
        {
            AppointmentId = AppointmentId,
            PatientId = PatientId,
            OldStartTime = OldStart,
            OldEndTime = OldEnd,
            NewStartTime = NewStart,
            NewEndTime = NewEnd,
            OccurredOn = OccurredOn
        };

        await Should.ThrowAsync<InvalidOperationException>(() => handler.HandleAsync(integrationEvent, CancellationToken.None));

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_RepositoryReturnsDuplicate_When_Handling_Then_TreatedAsSuccess()
    {
        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.Duplicate("Notification already exists for this event.")));

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<AppointmentRescheduledIntegrationEventHandler>>();
        var handler = new AppointmentRescheduledIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new AppointmentRescheduledIntegrationEvent
        {
            AppointmentId = AppointmentId,
            PatientId = PatientId,
            OldStartTime = OldStart,
            OldEndTime = OldEnd,
            NewStartTime = NewStart,
            NewEndTime = NewEnd,
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None).ShouldNotThrowAsync();

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
