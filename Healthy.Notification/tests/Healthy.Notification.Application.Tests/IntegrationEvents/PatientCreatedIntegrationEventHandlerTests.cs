using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

public sealed class PatientCreatedIntegrationEventHandlerTests
{
    private static readonly Guid PatientId = Guid.NewGuid();
    private static readonly DateTime OccurredOn = DateTime.UtcNow;
    private const string FirstName = "Jane";
    private const string LastName = "Doe";

    [Fact]
    public async Task HandleAsync_WhenRepositorySucceeds_CreatesNotificationWithExpectedData()
    {
        var repository = new Mock<INotificationRepository>();
        Notification.Domain.Entities.Notification? captured = null;
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification.Domain.Entities.Notification, CancellationToken>((n, _) => captured = n)
            .ReturnsAsync(Result.Success());

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<PatientCreatedIntegrationEventHandler>>();
        var handler = new PatientCreatedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new PatientCreatedIntegrationEvent
        {
            PatientId = PatientId,
            FirstName = FirstName,
            LastName = LastName,
            DateOfBirth = new DateOnly(1990, 5, 15),
            Email = "jane@example.com",
            PhoneNumber = "+1234567890",
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
        captured.ShouldNotBeNull();
        captured.TargetId.ShouldBe(PatientId);
        captured.TargetType.ShouldBe("Patient");
        captured.Title.ShouldBe("Welcome");
        captured.Body.ShouldContain(FirstName);
        captured.Body.ShouldContain(LastName);
        captured.Type.ShouldBe("PatientCreated");
        captured.Source.ShouldBe("MedicalRecords");
        captured.RelatedEntityId.ShouldBe(PatientId);
    }

    [Fact]
    public async Task Given_RepositoryReturnsNotFound_When_Handling_Then_ThrowsSoTheMessageIsRetried()
    {
        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("Notification", Guid.Empty)));

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<PatientCreatedIntegrationEventHandler>>();
        var handler = new PatientCreatedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new PatientCreatedIntegrationEvent
        {
            PatientId = PatientId,
            FirstName = FirstName,
            LastName = LastName,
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

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<PatientCreatedIntegrationEventHandler>>();
        var handler = new PatientCreatedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new PatientCreatedIntegrationEvent
        {
            PatientId = PatientId,
            FirstName = FirstName,
            LastName = LastName,
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None).ShouldNotThrowAsync();

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
