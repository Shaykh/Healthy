using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Billing;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

public sealed class InvoiceCreatedIntegrationEventHandlerTests
{
    private static readonly Guid InvoiceId = Guid.NewGuid();
    private static readonly Guid PatientId = Guid.NewGuid();
    private static readonly DateTime OccurredOn = DateTime.UtcNow;
    private const string InvoiceNumber = "INV-2025-001";
    private const string Status = "Draft";
    private const decimal Amount = 150.50m;
    private const string Currency = "USD";

    [Fact]
    public async Task HandleAsync_WhenRepositorySucceeds_CreatesNotificationWithExpectedData()
    {
        var repository = new Mock<INotificationRepository>();
        Notification.Domain.Entities.Notification? captured = null;
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification.Domain.Entities.Notification, CancellationToken>((n, _) => captured = n)
            .ReturnsAsync(Result.Success());

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<InvoiceCreatedIntegrationEventHandler>>();
        var handler = new InvoiceCreatedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new InvoiceCreatedIntegrationEvent
        {
            InvoiceId = InvoiceId,
            PatientId = PatientId,
            InvoiceNumber = InvoiceNumber,
            Status = Status,
            Amount = Amount,
            Currency = Currency,
            IssueDate = new DateOnly(2025, 3, 1),
            DueDate = new DateOnly(2025, 3, 31),
            Description = "Consultation",
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
        captured.ShouldNotBeNull();
        captured.TargetId.ShouldBe(PatientId);
        captured.TargetType.ShouldBe("Patient");
        captured.Title.ShouldBe("New invoice");
        captured.Body.ShouldContain(InvoiceNumber);
        captured.Body.ShouldContain(Currency);
        captured.Body.ShouldContain(Amount.ToString("N2"));
        captured.Body.ShouldContain(Status);
        captured.Type.ShouldBe("InvoiceCreated");
        captured.Source.ShouldBe("Billing");
        captured.RelatedEntityId.ShouldBe(InvoiceId);
    }

    [Fact]
    public async Task Given_RepositoryReturnsNotFound_When_Handling_Then_ThrowsSoTheMessageIsRetried()
    {
        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("Notification", Guid.Empty)));

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<InvoiceCreatedIntegrationEventHandler>>();
        var handler = new InvoiceCreatedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new InvoiceCreatedIntegrationEvent
        {
            InvoiceId = InvoiceId,
            PatientId = PatientId,
            InvoiceNumber = InvoiceNumber,
            Status = Status,
            Amount = Amount,
            Currency = Currency,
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

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<InvoiceCreatedIntegrationEventHandler>>();
        var handler = new InvoiceCreatedIntegrationEventHandler(repository.Object, logger.Object);

        var integrationEvent = new InvoiceCreatedIntegrationEvent
        {
            InvoiceId = InvoiceId,
            PatientId = PatientId,
            InvoiceNumber = InvoiceNumber,
            Status = Status,
            Amount = Amount,
            Currency = Currency,
            OccurredOn = OccurredOn
        };

        await handler.HandleAsync(integrationEvent, CancellationToken.None).ShouldNotThrowAsync();

        repository.Verify(r => r.AddAsync(It.IsAny<Notification.Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
