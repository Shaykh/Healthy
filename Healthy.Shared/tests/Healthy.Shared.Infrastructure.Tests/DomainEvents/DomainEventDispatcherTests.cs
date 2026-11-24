using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Events;
using Healthy.Shared.Infrastructure.DomainEvents;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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

        // Le mock de médiateur joue le rôle de l'IPublisher enregistré par AddMediatR (chemin de coexistence, D6).
        var services = new ServiceCollection();
        services.AddSingleton<IPublisher>(_mediatorMock.Object);
        _dispatcher = new DomainEventDispatcher(services.BuildServiceProvider(), _loggerMock.Object);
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

    // ---------------------------------------------------------------- Coexistence : IDomainEventHandler et MediatR (D6, D10)

    private static DomainEventDispatcher CreateDispatcher(IServiceProvider provider) =>
        new(provider, NullLogger<DomainEventDispatcher>.Instance);

    [Fact]
    public async Task GivenOnlyNewHandlers_WhenDispatching_ThenAllAreCalledSequentiallyInRegistrationOrder()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton(calls);
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, FirstDomainEventHandler>();
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, SecondDomainEventHandler>();

        await CreateDispatcher(services.BuildServiceProvider()).DispatchAsync(new TestDomainEvent(Guid.NewGuid()));

        calls.ShouldBe(["first", "second"]);
    }

    [Fact]
    public async Task GivenOnlyNewHandlers_WhenDispatchingBatch_ThenEachEventReachesItsHandlers()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton(calls);
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, FirstDomainEventHandler>();
        var events = new List<IDomainEvent> { new TestDomainEvent(Guid.NewGuid()), new TestDomainEvent(Guid.NewGuid()) };

        await CreateDispatcher(services.BuildServiceProvider()).DispatchAsync(events);

        calls.ShouldBe(["first", "first"]);
    }

    [Fact]
    public async Task GivenOnlyOldMediatRHandlers_WhenDispatching_ThenNotificationHandlerIsCalledOnce()
    {
        var calls = new List<string>();
        var provider = BuildMediatRProvider(calls, withNewHandler: false);

        await CreateDispatcher(provider).DispatchAsync(new TestDomainEvent(Guid.NewGuid()));

        calls.ShouldBe(["legacy"]);
    }

    [Fact]
    public async Task GivenNewAndOldHandlers_WhenDispatching_ThenEachIsCalledExactlyOnce()
    {
        var calls = new List<string>();
        var provider = BuildMediatRProvider(calls, withNewHandler: true);

        await CreateDispatcher(provider).DispatchAsync(new TestDomainEvent(Guid.NewGuid()));

        calls.ShouldBe(["first", "legacy"]);
    }

    [Fact]
    public async Task GivenContainerWithoutMediatR_WhenResolvingAndDispatching_ThenDispatcherIsConstructedAndCallsNewHandlers()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(calls);
        services.AddScoped<IDomainEventHandler<TestDomainEvent>, FirstDomainEventHandler>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();

        var dispatcher = scope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>();
        await dispatcher.DispatchAsync(new TestDomainEvent(Guid.NewGuid()));

        scope.ServiceProvider.GetService<IPublisher>().ShouldBeNull();
        calls.ShouldBe(["first"]);
    }

    [Fact]
    public async Task GivenEventWithoutAnyHandlerAndWithoutMediatR_WhenDispatching_ThenCompletesWithoutError()
    {
        var provider = new ServiceCollection().BuildServiceProvider();

        await Should.NotThrowAsync(async () =>
            await CreateDispatcher(provider).DispatchAsync(new TestDomainEvent(Guid.NewGuid())));
    }

    [Fact]
    public async Task GivenFailingNewHandler_WhenDispatching_ThenExceptionPropagatesAndNextHandlersAndPublisherAreSkipped()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton(calls);
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, FailingDomainEventHandler>();
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, SecondDomainEventHandler>();
        services.AddSingleton<IPublisher>(_mediatorMock.Object);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await CreateDispatcher(services.BuildServiceProvider()).DispatchAsync(new TestDomainEvent(Guid.NewGuid())));

        calls.ShouldBeEmpty();
        _mediatorMock.Verify(m => m.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Conteneur avec le vrai MediatR et le seul handler hérité de ce fichier ; le handler nouveau est optionnel.</summary>
    private static ServiceProvider BuildMediatRProvider(List<string> calls, bool withNewHandler)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(calls);
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<DomainEventDispatcherTests>());
        if (withNewHandler)
        {
            services.AddScoped<IDomainEventHandler<TestDomainEvent>, FirstDomainEventHandler>();
        }

        return services.BuildServiceProvider();
    }
}

internal sealed class FirstDomainEventHandler(List<string> calls) : IDomainEventHandler<TestDomainEvent>
{
    public Task HandleAsync(TestDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        calls.Add("first");
        return Task.CompletedTask;
    }
}

internal sealed class SecondDomainEventHandler(List<string> calls) : IDomainEventHandler<TestDomainEvent>
{
    public Task HandleAsync(TestDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        calls.Add("second");
        return Task.CompletedTask;
    }
}

internal sealed class FailingDomainEventHandler : IDomainEventHandler<TestDomainEvent>
{
    public Task HandleAsync(TestDomainEvent domainEvent, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Handler failed");
}

/// <summary>Handler hérité (MediatR), retiré avec MediatR à la Task 13.</summary>
internal sealed class LegacyNotificationHandler(List<string> calls)
    : INotificationHandler<DomainEventNotification<TestDomainEvent>>
{
    public Task Handle(DomainEventNotification<TestDomainEvent> notification, CancellationToken cancellationToken)
    {
        calls.Add("legacy");
        return Task.CompletedTask;
    }
}
