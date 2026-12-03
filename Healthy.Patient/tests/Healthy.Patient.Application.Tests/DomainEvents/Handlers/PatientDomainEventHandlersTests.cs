using System.Text.Json;
using Healthy.Patient.Application.DomainEvents.Handlers;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Patient.Application.Tests.DomainEvents.Handlers;

/// <summary>
/// Les handlers d'événements de domaine écrivent dans l'outbox (jamais directement sur le bus) et sont appelés par <c>HandleAsync</c>.
/// Les tests figent la routing key, le nom du type d'événement et le payload complet
/// (champs de <c>docs/events/catalogue-evenements.md</c>, § Patient).
/// </summary>
public class PatientDomainEventHandlersTests
{
    private static readonly string[] CatalogueFields =
    [
        "patientId", "firstName", "lastName", "dateOfBirth", "email", "phoneNumber"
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
    public async Task GivenPatientCreatedEvent_WhenHandling_ThenEnqueuesPatientCreatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new PatientCreatedEventHandler(_outboxWriterMock.Object, NullLogger<PatientCreatedEventHandler>.Instance);
        var domainEvent = new PatientCreatedEvent(
            Guid.NewGuid(), "Jane", "Doe", new DateOnly(1990, 5, 15), "jane@example.com", "+1234567890");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("patient.created");
        typeName.ShouldBe(typeof(PatientCreatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Patient.PatientCreatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<PatientCreatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.FirstName.ShouldBe("Jane");
        integrationEvent.LastName.ShouldBe("Doe");
        integrationEvent.DateOfBirth.ShouldBe(new DateOnly(1990, 5, 15));
        integrationEvent.Email.ShouldBe("jane@example.com");
        integrationEvent.PhoneNumber.ShouldBe("+1234567890");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenPatientUpdatedEvent_WhenHandling_ThenEnqueuesPatientUpdatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new PatientUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<PatientUpdatedEventHandler>.Instance);
        var domainEvent = new PatientUpdatedEvent(
            Guid.NewGuid(), "John", "Smith", new DateOnly(1985, 1, 2), "john@example.com", "+33600000000");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("patient.updated");
        typeName.ShouldBe(typeof(PatientUpdatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Patient.PatientUpdatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<PatientUpdatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.FirstName.ShouldBe("John");
        integrationEvent.LastName.ShouldBe("Smith");
        integrationEvent.DateOfBirth.ShouldBe(new DateOnly(1985, 1, 2));
        integrationEvent.Email.ShouldBe("john@example.com");
        integrationEvent.PhoneNumber.ShouldBe("+33600000000");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenPatientCreatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullInPayload()
    {
        SetupEnqueue();
        var handler = new PatientCreatedEventHandler(_outboxWriterMock.Object, NullLogger<PatientCreatedEventHandler>.Instance);
        var domainEvent = new PatientCreatedEvent(Guid.NewGuid(), "Jane", "Doe", new DateOnly(1990, 5, 15), null, null);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var integrationEvent = JsonSerializer.Deserialize<PatientCreatedIntegrationEvent>(CapturedEnqueue().Payload, IntegrationEventJson.Options)!;
        integrationEvent.Email.ShouldBeNull();
        integrationEvent.PhoneNumber.ShouldBeNull();
    }

    [Fact]
    public async Task GivenPatientUpdatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullInPayload()
    {
        SetupEnqueue();
        var handler = new PatientUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<PatientUpdatedEventHandler>.Instance);
        var domainEvent = new PatientUpdatedEvent(Guid.NewGuid(), "John", "Smith", new DateOnly(1985, 1, 2), null, null);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var integrationEvent = JsonSerializer.Deserialize<PatientUpdatedIntegrationEvent>(CapturedEnqueue().Payload, IntegrationEventJson.Options)!;
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.FirstName.ShouldBe("John");
        integrationEvent.LastName.ShouldBe("Smith");
        integrationEvent.DateOfBirth.ShouldBe(new DateOnly(1985, 1, 2));
        integrationEvent.Email.ShouldBeNull();
        integrationEvent.PhoneNumber.ShouldBeNull();
    }

    private static void AssertCatalogueFieldsPresent(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var field in CatalogueFields)
            names.ShouldContain(field, $"the outbox payload must contain the catalogue field '{field}'");
    }
}
