using System.Text.Json;
using Healthy.Billing.Application.DomainEvents.Handlers;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Billing;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.DomainEvents.Handlers;

/// <summary>
/// Les handlers d'événements de domaine écrivent dans l'outbox (jamais directement sur le bus) et sont appelés par <c>HandleAsync</c>.
/// Les tests figent la routing key, le nom du type d'événement et le payload complet
/// (champs de <c>docs/events/catalogue-evenements.md</c>, § Billing).
/// </summary>
public class InvoiceDomainEventHandlersTests
{
    private static readonly string[] CatalogueFields =
    [
        "invoiceId", "patientId", "invoiceNumber", "status", "amount", "currency", "issueDate", "dueDate", "description"
    ];

    private readonly Mock<IOutboxWriter> _outboxWriterMock = new();

    private (string RoutingKey, string TypeName, string Payload) CapturedEnqueue()
    {
        var call = _outboxWriterMock.Invocations.Single(i => i.Method.Name == nameof(IOutboxWriter.EnqueueAsync));
        var integrationEvent = (IntegrationEvent)call.Arguments[1];
        return ((string)call.Arguments[0], integrationEvent.GetType().FullName!, JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), IntegrationEventJson.Options));
    }

    // Mock lâche : Moq renvoie une tâche terminée pour un EnqueueAsync générique non configuré (le test lit l'événement typé transmis).
    private static void SetupEnqueue()
    {
    }

    [Fact]
    public async Task GivenInvoiceCreatedEvent_WhenHandling_ThenEnqueuesBillingInvoiceCreatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new InvoiceCreatedEventHandler(_outboxWriterMock.Object, NullLogger<InvoiceCreatedEventHandler>.Instance);
        var domainEvent = new InvoiceCreatedEvent(
            Guid.NewGuid(), Guid.NewGuid(), "INV-2026-00001", InvoiceStatus.Issued, 123.45m, "XOF",
            new DateOnly(2026, 11, 24), new DateOnly(2026, 12, 24), "Consultation");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("billing.invoice.created");
        typeName.ShouldBe(typeof(InvoiceCreatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Billing.InvoiceCreatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<InvoiceCreatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.InvoiceId.ShouldBe(domainEvent.InvoiceId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.InvoiceNumber.ShouldBe("INV-2026-00001");
        integrationEvent.Status.ShouldBe("Issued");
        integrationEvent.Amount.ShouldBe(123.45m);
        integrationEvent.Currency.ShouldBe("XOF");
        integrationEvent.IssueDate.ShouldBe(new DateOnly(2026, 11, 24));
        integrationEvent.DueDate.ShouldBe(new DateOnly(2026, 12, 24));
        integrationEvent.Description.ShouldBe("Consultation");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenInvoiceUpdatedEvent_WhenHandling_ThenEnqueuesBillingInvoiceUpdatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new InvoiceUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<InvoiceUpdatedEventHandler>.Instance);
        var domainEvent = new InvoiceUpdatedEvent(
            Guid.NewGuid(), Guid.NewGuid(), "INV-2026-00002", InvoiceStatus.Paid, 20m, "EUR",
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), "Soins");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("billing.invoice.updated");
        typeName.ShouldBe(typeof(InvoiceUpdatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Billing.InvoiceUpdatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<InvoiceUpdatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.InvoiceId.ShouldBe(domainEvent.InvoiceId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.InvoiceNumber.ShouldBe("INV-2026-00002");
        integrationEvent.Status.ShouldBe("Paid");
        integrationEvent.Amount.ShouldBe(20m);
        integrationEvent.Currency.ShouldBe("EUR");
        integrationEvent.IssueDate.ShouldBe(new DateOnly(2026, 11, 1));
        integrationEvent.DueDate.ShouldBe(new DateOnly(2026, 11, 30));
        integrationEvent.Description.ShouldBe("Soins");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenInvoiceCreatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullInPayload()
    {
        SetupEnqueue();
        var handler = new InvoiceCreatedEventHandler(_outboxWriterMock.Object, NullLogger<InvoiceCreatedEventHandler>.Instance);
        var domainEvent = new InvoiceCreatedEvent(
            Guid.NewGuid(), Guid.NewGuid(), "INV-2026-00003", InvoiceStatus.Draft, 0m, "USD", new DateOnly(2026, 11, 24), null, null);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var integrationEvent = JsonSerializer.Deserialize<InvoiceCreatedIntegrationEvent>(CapturedEnqueue().Payload, IntegrationEventJson.Options)!;
        integrationEvent.Status.ShouldBe("Draft");
        integrationEvent.DueDate.ShouldBeNull();
        integrationEvent.Description.ShouldBeNull();
    }

    private static void AssertCatalogueFieldsPresent(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var field in CatalogueFields)
            names.ShouldContain(field, $"the outbox payload must contain the catalogue field '{field}'");
    }
}
