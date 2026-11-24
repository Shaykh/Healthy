using System.Text.Json;
using Healthy.Inventory.Application.DomainEvents.Handlers;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Inventory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Inventory.Application.Tests.DomainEvents.Handlers;

/// <summary>
/// Les gestionnaires d'événements de domaine écrivent dans l'outbox (jamais directement sur le bus) et sont appelés par <c>HandleAsync</c>.
/// Les tests figent la clé de routage, le nom du type d'événement et la charge utile complète
/// (champs de <c>docs/events/catalogue-evenements.md</c>, § Inventory).
/// </summary>
public class InventoryDomainEventHandlersTests
{
    private static readonly string[] CatalogueFields = ["itemId", "itemCode", "name", "category", "unit", "quantity"];

    private readonly Mock<IOutboxWriter> _outboxWriterMock = new();

    private (string RoutingKey, string TypeName, string Payload) CapturedEnqueue()
    {
        var call = _outboxWriterMock.Invocations.Single(i => i.Method.Name == nameof(IOutboxWriter.EnqueueAsync));
        return ((string)call.Arguments[0], (string)call.Arguments[1], (string)call.Arguments[2]);
    }

    private void SetupEnqueue() =>
        _outboxWriterMock
            .Setup(w => w.EnqueueAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

    [Fact]
    public async Task GivenInventoryItemCreatedEvent_WhenHandling_ThenEnqueuesItemCreatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new InventoryItemCreatedEventHandler(_outboxWriterMock.Object, NullLogger<InventoryItemCreatedEventHandler>.Instance);
        var domainEvent = new InventoryItemCreatedEvent(Guid.NewGuid(), "MED-001", "Bandages", "Supplies", 100.5m, "pieces");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("inventory.item.created");
        typeName.ShouldBe(typeof(ItemCreatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Inventory.ItemCreatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<ItemCreatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.ItemId.ShouldBe(domainEvent.ItemId);
        integrationEvent.ItemCode.ShouldBe("MED-001");
        integrationEvent.Name.ShouldBe("Bandages");
        integrationEvent.Category.ShouldBe("Supplies");
        integrationEvent.Quantity.ShouldBe(100.5m);
        integrationEvent.Unit.ShouldBe("pieces");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenInventoryItemUpdatedEvent_WhenHandling_ThenEnqueuesItemUpdatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new InventoryItemUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<InventoryItemUpdatedEventHandler>.Instance);
        var domainEvent = new InventoryItemUpdatedEvent(Guid.NewGuid(), "MED-002", "Gloves", "Equipment", 0m, "boxes");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("inventory.item.updated");
        typeName.ShouldBe(typeof(ItemUpdatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Inventory.ItemUpdatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<ItemUpdatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.ItemId.ShouldBe(domainEvent.ItemId);
        integrationEvent.ItemCode.ShouldBe("MED-002");
        integrationEvent.Name.ShouldBe("Gloves");
        integrationEvent.Category.ShouldBe("Equipment");
        integrationEvent.Quantity.ShouldBe(0m);
        integrationEvent.Unit.ShouldBe("boxes");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    private static void AssertCatalogueFieldsPresent(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var field in CatalogueFields)
            names.ShouldContain(field, $"the outbox payload must contain the catalogue field '{field}'");
    }
}
