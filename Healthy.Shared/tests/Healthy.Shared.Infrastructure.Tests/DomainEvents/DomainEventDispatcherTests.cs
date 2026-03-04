using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Events;
using Healthy.Shared.Infrastructure.DomainEvents;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.DomainEvents;

/// <summary>
/// Unit tests for DomainEventDispatcher.
/// </summary>
public class DomainEventDispatcherTests
{
    private readonly Mock<IMediator> _mediatorMock;
    private readonly Mock<ILogger<DomainEventDispatcher>> _loggerMock;
    private readonly DomainEventDispatcher _dispatcher;

    public DomainEventDispatcherTests()
    {
        _mediatorMock = new Mock<IMediator>();
        _loggerMock = new Mock<ILogger<DomainEventDispatcher>>();
        _dispatcher = new DomainEventDispatcher(_mediatorMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task GivenDomainEvent_WhenDispatching_ThenPublishesNotification()
    {
        // Arrange
        var aggregateId = Guid.NewGuid();
        var domainEvent = new TestDomainEvent(aggregateId);

        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<DomainEventNotification<TestDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await _dispatcher.DispatchAsync(domainEvent);

        // Assert
        _mediatorMock.Verify(
            m => m.Publish(
                It.Is<DomainEventNotification<TestDomainEvent>>(n => n.DomainEvent == domainEvent),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenMultipleDomainEvents_WhenDispatching_ThenPublishesAllEvents()
    {
        // Arrange
        var event1 = new TestDomainEvent(Guid.NewGuid());
        var event2 = new TestDomainEvent(Guid.NewGuid());
        var events = new List<IDomainEvent> { event1, event2 };

        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await _dispatcher.DispatchAsync(events);

        // Assert
        _mediatorMock.Verify(
            m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task GivenEmptyEventList_WhenDispatching_ThenDoesNotPublish()
    {
        // Arrange
        var events = new List<IDomainEvent>();

        // Act
        await _dispatcher.DispatchAsync(events);

        // Assert
        _mediatorMock.Verify(
            m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenPublishException_WhenDispatching_ThenThrowsException()
    {
        // Arrange
        var domainEvent = new TestDomainEvent(Guid.NewGuid());

        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Publish failed"));

        // Act & Assert
        await Should.ThrowAsync<Exception>(async () => await _dispatcher.DispatchAsync(domainEvent));
    }

    [Fact]
    public async Task GivenNullEventCollection_WhenDispatching_ThenThrowsArgumentNullException()
    {
        await Should.ThrowAsync<ArgumentNullException>(async () =>
            await _dispatcher.DispatchAsync(null!));
    }

    [Fact]
    public async Task GivenBatchWithNullElement_WhenDispatching_ThenSkipsNullAndDispatchesRest()
    {
        var event1 = new TestDomainEvent(Guid.NewGuid());
        var events = new List<IDomainEvent?> { event1, null!, new TestDomainEvent(Guid.NewGuid()) };

        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _dispatcher.DispatchAsync(events!);

        _mediatorMock.Verify(
            m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }
}
