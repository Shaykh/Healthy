using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Shouldly;

namespace Healthy.Shared.Domain.Tests.Common;

internal record TestDomainEvent(Guid AggregateId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}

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
        var aggregate = new TestAggregate();
        var events = aggregate.DomainEvents;
        events.ShouldNotBeNull();
        events.Count.ShouldBe(0);
    }

    [Fact]
    public void GivenAggregate_WhenRaisingDomainEvent_ThenEventIsAddedToCollection()
    {
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        aggregate.DomainEvents.Count.ShouldBe(1);
        aggregate.DomainEvents.First().ShouldBeOfType<TestDomainEvent>();
    }

    [Fact]
    public void GivenAggregate_WhenRaisingMultipleEvents_ThenAllEventsAreAdded()
    {
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();
        aggregate.DomainEvents.Count.ShouldBe(3);
        aggregate.DomainEvents.All(e => e is TestDomainEvent).ShouldBeTrue();
    }

    [Fact]
    public void GivenAggregateWithEvents_WhenClearingEvents_ThenCollectionIsEmpty()
    {
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();
        aggregate.ClearDomainEvents();
        aggregate.DomainEvents.Count.ShouldBe(0);
    }

    [Fact]
    public void GivenAggregateWithClearedEvents_WhenRaisingNewEvent_ThenOnlyNewEventExists()
    {
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        aggregate.RaiseTestEvent();
        aggregate.ClearDomainEvents();
        aggregate.RaiseTestEvent();
        aggregate.DomainEvents.Count.ShouldBe(1);
    }

    [Fact]
    public void GivenAggregate_WhenAccessingDomainEvents_ThenCollectionIsReadOnly()
    {
        var aggregate = new TestAggregate();
        aggregate.RaiseTestEvent();
        var events = aggregate.DomainEvents;
        Should.Throw<NotSupportedException>(() => ((ICollection<IDomainEvent>)events).Add(new TestDomainEvent(Guid.NewGuid())));
    }

    [Fact]
    public void GivenAggregate_WhenRaisingEvent_ThenEventHasCorrectAggregateId()
    {
        var aggregateId = Guid.NewGuid();
        var aggregate = new TestAggregate(aggregateId);
        aggregate.RaiseTestEvent();
        var testEvent = (TestDomainEvent)aggregate.DomainEvents.First();
        testEvent.AggregateId.ShouldBe(aggregateId);
    }

    [Fact]
    public void GivenAggregate_WhenRaisingEvent_ThenEventOccurredOnIsSet()
    {
        var aggregate = new TestAggregate();
        var beforeEvent = DateTime.UtcNow;
        aggregate.RaiseTestEvent();
        var testEvent = (TestDomainEvent)aggregate.DomainEvents.First();
        testEvent.OccurredOn.ShouldBeGreaterThanOrEqualTo(beforeEvent);
        testEvent.OccurredOn.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }
}
