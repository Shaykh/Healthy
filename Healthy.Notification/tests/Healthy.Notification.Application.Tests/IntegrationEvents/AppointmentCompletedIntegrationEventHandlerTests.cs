using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

public sealed class AppointmentCompletedIntegrationEventHandlerTests
{
    private static readonly Guid AppointmentId = Guid.NewGuid();
    private static readonly Guid PatientId = Guid.NewGuid();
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

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<AppointmentCompletedIntegrationEventHandler>>();
        var handler = new AppointmentCompletedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = AppointmentId,
            PatientId = PatientId,
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
        captured.ShouldNotBeNull();
        captured.TargetId.ShouldBe(PatientId);
        captured.TargetType.ShouldBe("Patient");
        captured.Title.ShouldBe("Appointment completed");
        captured.Body.ShouldContain("completed");
        captured.Body.ShouldContain("invoice");
        captured.Type.ShouldBe("AppointmentCompleted");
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

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<AppointmentCompletedIntegrationEventHandler>>();
        var handler = new AppointmentCompletedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = AppointmentId,
            PatientId = PatientId,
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

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<AppointmentCompletedIntegrationEventHandler>>();
        var handler = new AppointmentCompletedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = AppointmentId,
            PatientId = PatientId,
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None).ShouldNotThrowAsync();

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
