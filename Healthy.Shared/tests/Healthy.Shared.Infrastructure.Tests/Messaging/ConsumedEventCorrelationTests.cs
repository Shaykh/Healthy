using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.IntegrationEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>REV-09-006 : le <c>CorrelationId</c> de l'événement consommé est repris par les événements que son gestionnaire produit.</summary>
public sealed class ConsumedEventCorrelationTests
{
    [EventClassification(DataClassification.Internal)]
    private sealed record ConsumedEvent : IntegrationEvent;

    [EventClassification(DataClassification.Internal)]
    private sealed record ProducedEvent : IntegrationEvent;

    private sealed class OutboxDbContext(DbContextOptions<OutboxDbContext> options) : DbContext(options), IHasOutbox
    {
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    }

    private sealed class NoEstablishment : IEstablishmentContext
    {
        public Guid? EstablishmentId => null;
        public Guid? PatientId => null;
    }

    /// <summary>Gestionnaire qui produit un événement dans l'outbox, comme un gestionnaire de service réel.</summary>
    private sealed class ProducingHandler(OutboxDbContext context, ICorrelationIdAccessor correlation) : IIntegrationEventHandler<ConsumedEvent>
    {
        public string? SeenByAccessor { get; private set; }

        public async Task HandleAsync(ConsumedEvent integrationEvent, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            SeenByAccessor = correlation.GetCorrelationId();
            var writer = new EfCoreOutboxWriter(
                context, new ConfigurationBuilder().Build(), correlation, new NoEstablishment());
            await writer.EnqueueAsync("test.produced", new ProducedEvent(), cancellationToken);
        }
    }

    private static ServiceProvider BuildProvider(OutboxDbContext context)
    {
        var services = new ServiceCollection();
        services.AddCorrelationId();
        services.AddSingleton(context);
        services.AddScoped<ProducingHandler>();
        services.AddScoped<IIntegrationEventHandler<ConsumedEvent>>(sp => sp.GetRequiredService<ProducingHandler>());
        return services.BuildServiceProvider();
    }

    private static OutboxDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<OutboxDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Given_ConsumedEventWithCorrelation_When_HandlerEnqueuesEvent_Then_SameCorrelationId()
    {
        await using var context = CreateContext();
        await using var provider = BuildProvider(context);
        using var scope = provider.CreateScope();

        await new IntegrationEventInvoker<ConsumedEvent>().InvokeAsync(
            scope.ServiceProvider, new ConsumedEvent { CorrelationId = "corr-from-message" });

        var payload = JsonSerializer.Deserialize<JsonElement>(context.OutboxMessages.Local.Single().PayloadJson);
        payload.GetProperty("correlationId").GetString().ShouldBe("corr-from-message");
        scope.ServiceProvider.GetRequiredService<ProducingHandler>().SeenByAccessor.ShouldBe("corr-from-message");
    }

    [Fact]
    public async Task Given_ConsumedEventWithoutCorrelation_When_HandlerEnqueuesEvent_Then_CorrelationIdStaysNull()
    {
        await using var context = CreateContext();
        await using var provider = BuildProvider(context);
        using var scope = provider.CreateScope();

        await new IntegrationEventInvoker<ConsumedEvent>().InvokeAsync(scope.ServiceProvider, new ConsumedEvent());

        var payload = JsonSerializer.Deserialize<JsonElement>(context.OutboxMessages.Local.Single().PayloadJson);
        payload.GetProperty("correlationId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Given_HandlerCompleted_When_NextCallHasNoCorrelation_Then_PreviousCorrelationDoesNotLeak()
    {
        await using var context = CreateContext();
        await using var provider = BuildProvider(context);
        using var scope = provider.CreateScope();
        var invoker = new IntegrationEventInvoker<ConsumedEvent>();

        await invoker.InvokeAsync(scope.ServiceProvider, new ConsumedEvent { CorrelationId = "first" });

        scope.ServiceProvider.GetRequiredService<ICorrelationIdAccessor>().GetCorrelationId().ShouldBeNull();
    }
}
