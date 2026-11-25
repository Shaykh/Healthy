using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Events;
using Healthy.Shared.Infrastructure.DomainEvents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.DomainEvents;

/// <summary>
/// Tests unitaires de <see cref="DomainEventDispatcher"/> : seuls les <see cref="IDomainEventHandler{TEvent}"/> sont appelés.
/// </summary>
public class DomainEventDispatcherTests
{
    private readonly RecordingDomainEventHandler _recorder = new();
    private readonly Mock<ILogger<DomainEventDispatcher>> _loggerMock;
    private readonly DomainEventDispatcher _dispatcher;

    public DomainEventDispatcherTests()
    {
        _loggerMock = new Mock<ILogger<DomainEventDispatcher>>();

        // Le gestionnaire d'enregistrement joue le rôle du gestionnaire de domaine d'un service.
        var services = new ServiceCollection();
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>>(_recorder);
        _dispatcher = new DomainEventDispatcher(services.BuildServiceProvider(), _loggerMock.Object);
    }

    [Fact]
    public async Task GivenDomainEvent_WhenDispatching_ThenHandlerReceivesTheEvent()
    {
        // Arrange
        var domainEvent = new TestDomainEvent(Guid.NewGuid());

        // Act
        await _dispatcher.DispatchAsync(domainEvent);

        // Assert
        _recorder.Events.ShouldBe([domainEvent]);
    }

    [Fact]
    public async Task GivenMultipleDomainEvents_WhenDispatching_ThenHandlerReceivesAllEvents()
    {
        // Arrange
        var event1 = new TestDomainEvent(Guid.NewGuid());
        var event2 = new TestDomainEvent(Guid.NewGuid());
        var events = new List<IDomainEvent> { event1, event2 };

        // Act
        await _dispatcher.DispatchAsync(events);

        // Assert
        _recorder.Events.ShouldBe([event1, event2]);
    }

    [Fact]
    public async Task GivenEmptyEventList_WhenDispatching_ThenNoHandlerIsCalled()
    {
        // Arrange
        var events = new List<IDomainEvent>();

        // Act
        await _dispatcher.DispatchAsync(events);

        // Assert
        _recorder.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task GivenHandlerException_WhenDispatching_ThenThrowsException()
    {
        // Arrange
        var domainEvent = new TestDomainEvent(Guid.NewGuid());
        var services = new ServiceCollection();
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>>(new ThrowingDomainEventHandler(new Exception("Publish failed")));
        var dispatcher = new DomainEventDispatcher(services.BuildServiceProvider(), _loggerMock.Object);

        // Act & Assert
        await Should.ThrowAsync<Exception>(async () => await dispatcher.DispatchAsync(domainEvent));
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
        var event2 = new TestDomainEvent(Guid.NewGuid());
        var events = new List<IDomainEvent?> { event1, null!, event2 };

        await _dispatcher.DispatchAsync(events!);

        _recorder.Events.ShouldBe([event1, event2]);
    }

    // ---------------------------------------------------------------- Résolution des gestionnaires (D10)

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
    public async Task GivenScopedContainer_WhenResolvingAndDispatching_ThenDispatcherIsConstructedAndCallsHandlers()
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

        calls.ShouldBe(["first"]);
    }

    [Fact]
    public async Task GivenEventWithoutAnyHandler_WhenDispatching_ThenCompletesWithoutError()
    {
        var provider = new ServiceCollection().BuildServiceProvider();

        await Should.NotThrowAsync(async () =>
            await CreateDispatcher(provider).DispatchAsync(new TestDomainEvent(Guid.NewGuid())));
    }

    [Fact]
    public async Task GivenFailingNewHandler_WhenDispatching_ThenExceptionPropagatesAndNextHandlersAreSkipped()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton(calls);
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, FailingDomainEventHandler>();
        services.AddSingleton<IDomainEventHandler<TestDomainEvent>, SecondDomainEventHandler>();

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await CreateDispatcher(services.BuildServiceProvider()).DispatchAsync(new TestDomainEvent(Guid.NewGuid())));

        calls.ShouldBeEmpty();
    }
}

internal sealed class RecordingDomainEventHandler : IDomainEventHandler<TestDomainEvent>
{
    public List<TestDomainEvent> Events { get; } = [];

    public Task HandleAsync(TestDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        Events.Add(domainEvent);
        return Task.CompletedTask;
    }
}

internal sealed class ThrowingDomainEventHandler(Exception exception) : IDomainEventHandler<TestDomainEvent>
{
    public Task HandleAsync(TestDomainEvent domainEvent, CancellationToken cancellationToken) => throw exception;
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
