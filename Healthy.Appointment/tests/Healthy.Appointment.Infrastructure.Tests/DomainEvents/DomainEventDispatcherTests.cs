using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Appointment.Infrastructure.DomainEvents;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.DomainEvents;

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
        var domainEvent = new AppointmentCreatedEvent(
            Guid.NewGuid(),
            PatientId.CreateNew(),
            StaffId.CreateNew(),
            AppointmentTime.Create(DateTime.UtcNow.AddDays(1), TimeSpan.FromHours(1)).Value);

        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<DomainEventNotification<AppointmentCreatedEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await _dispatcher.DispatchAsync(domainEvent);

        // Assert
        _mediatorMock.Verify(
            m => m.Publish(
                It.Is<DomainEventNotification<AppointmentCreatedEvent>>(n => n.DomainEvent == domainEvent),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenMultipleDomainEvents_WhenDispatching_ThenPublishesAllEvents()
    {
        // Arrange
        var event1 = new AppointmentCreatedEvent(
            Guid.NewGuid(),
            PatientId.CreateNew(),
            StaffId.CreateNew(),
            AppointmentTime.Create(DateTime.UtcNow.AddDays(1), TimeSpan.FromHours(1)).Value);

        var event2 = new AppointmentConfirmedEvent(Guid.NewGuid());

        var events = new List<IDomainEvent> { event1, event2 };

        // Setup mock to handle any INotification (since reflection-based dispatch uses generic method)
        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await _dispatcher.DispatchAsync(events);

        // Assert
        // Verify that Publish was called twice (once for each event)
        // The reflection-based dispatch calls the generic DispatchAsync<T> for each event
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
        var domainEvent = new AppointmentCreatedEvent(
            Guid.NewGuid(),
            PatientId.CreateNew(),
            StaffId.CreateNew(),
            AppointmentTime.Create(DateTime.UtcNow.AddDays(1), TimeSpan.FromHours(1)).Value);

        _mediatorMock
            .Setup(m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Publish failed"));

        // Act & Assert
        await Should.ThrowAsync<Exception>(async () => await _dispatcher.DispatchAsync(domainEvent));
    }
}
