using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Events;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Common;

// Test domain event for testing AggregateRoot
internal record TestDomainEvent(Guid AggregateId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}

// Test aggregate for testing AggregateRoot base class
internal class TestAggregate : AggregateRoot
{
    public TestAggregate() : base()
    {
    }

    public TestAggregate(Guid id) : base(id)
    {
    }

    public void RaiseTestEvent()
    {
        RaiseDomainEvent(new TestDomainEvent(Id));
    }
}

public class AggregateRootTests
{
    [Fact]
    public void GivenNewAggregate_WhenAccessingDomainEvents_ThenCollectionIsEmpty()
    {
        // Arrange
        var aggregate = new TestAggregate();

        // Act
        var events = aggregate.DomainEvents;

        // Assert
        events.ShouldNotBeNull();
        events.Count.ShouldBe(0);
    }

    [Fact]
    public void GivenAggregate_WhenRaisingDomainEvent_ThenEventIsAddedToCollection()
    {
        // Arrange
        var aggregate = new TestAggregate();

        // Act
        aggregate.RaiseTestEvent();

        // Assert
        aggregate.DomainEvents.Count.ShouldBe(1);
        aggregate.DomainEvents.First().ShouldBeOfType<TestDomainEvent>();
    }

    [Fact]
    public void GivenAggregate_WhenRaisingMultipleEvents_ThenAllEventsAreAdded()
    {
        // Arrange
        var aggregate = new TestAggregate();

        // Act
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();

        // Assert
        aggregate.DomainEvents.Count.ShouldBe(3);
        aggregate.DomainEvents.All(e => e is TestDomainEvent).ShouldBeTrue();
    }

    [Fact]
    public void GivenAggregateWithEvents_WhenClearingEvents_ThenCollectionIsEmpty()
    {
        // Arrange
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();

        // Act
        aggregate.ClearDomainEvents();

        // Assert
        aggregate.DomainEvents.Count.ShouldBe(0);
    }

    [Fact]
    public void GivenAggregateWithClearedEvents_WhenRaisingNewEvent_ThenOnlyNewEventExists()
    {
        // Arrange
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();
        aggregate.ClearDomainEvents();

        // Act
        aggregate.RaiseTestEvent();

        // Assert
        aggregate.DomainEvents.Count.ShouldBe(1);
    }

    [Fact]
    public void GivenAggregate_WhenAccessingDomainEvents_ThenCollectionIsReadOnly()
    {
        // Arrange
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();

        // Act & Assert
        var events = aggregate.DomainEvents;
        Should.Throw<NotSupportedException>(() => ((ICollection<IDomainEvent>)events).Add(new TestDomainEvent(Guid.NewGuid())));
    }

    [Fact]
    public void GivenAggregate_WhenRaisingEvent_ThenEventHasCorrectAggregateId()
    {
        // Arrange
        var aggregateId = Guid.NewGuid();
        var aggregate = new TestAggregate(aggregateId);

        // Act
        aggregate.RaiseTestEvent();

        // Assert
        var testEvent = (TestDomainEvent)aggregate.DomainEvents.First();
        testEvent.AggregateId.ShouldBe(aggregateId);
    }

    [Fact]
    public void GivenAggregate_WhenRaisingEvent_ThenEventOccurredOnIsSet()
    {
        // Arrange
        var aggregate = new TestAggregate();
        var beforeEvent = DateTime.UtcNow;

        // Act
        aggregate.RaiseTestEvent();

        // Assert
        var testEvent = (TestDomainEvent)aggregate.DomainEvents.First();
        testEvent.OccurredOn.ShouldBeGreaterThanOrEqualTo(beforeEvent);
        testEvent.OccurredOn.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }
}
