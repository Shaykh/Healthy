using System.Text.Json;
using Healthy.MedicalRecords.Application.DomainEvents.Handlers;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.MedicalRecords.Application.Tests.DomainEvents.Handlers;

/// <summary>
/// Les handlers d'événements de domaine écrivent dans l'outbox (jamais directement sur le bus) et sont appelés par <c>HandleAsync</c>.
/// Les tests figent la routing key, le nom du type d'événement et le payload complet
/// (champs de <c>docs/events/catalogue-evenements.md</c>, § MedicalRecords ; le contenu du dossier n'y figure pas).
/// Ces deux événements n'ont aucun champ facultatif : le cas des valeurs nulles ne s'applique pas.
/// </summary>
public class MedicalRecordDomainEventHandlersTests
{
    private static readonly string[] CatalogueFields = ["recordId", "patientId", "recordType", "title", "recordDate"];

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
    public async Task GivenMedicalRecordCreatedEvent_WhenHandling_ThenEnqueuesRecordCreatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new MedicalRecordCreatedEventHandler(_outboxWriterMock.Object, NullLogger<MedicalRecordCreatedEventHandler>.Instance);
        var domainEvent = new MedicalRecordCreatedEvent(Guid.NewGuid(), Guid.NewGuid(), "Diagnosis", "Annual checkup", new DateTime(2026, 3, 14, 0, 0, 0, DateTimeKind.Utc));

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("medicalrecords.record.created");
        typeName.ShouldBe(typeof(MedicalRecordCreatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.MedicalRecords.MedicalRecordCreatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<MedicalRecordCreatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.RecordId.ShouldBe(domainEvent.RecordId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.RecordType.ShouldBe("Diagnosis");
        integrationEvent.Title.ShouldBe("Annual checkup");
        integrationEvent.RecordDate.ShouldBe(domainEvent.RecordDate);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenMedicalRecordUpdatedEvent_WhenHandling_ThenEnqueuesRecordUpdatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new MedicalRecordUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<MedicalRecordUpdatedEventHandler>.Instance);
        var domainEvent = new MedicalRecordUpdatedEvent(Guid.NewGuid(), Guid.NewGuid(), "Treatment", "Updated plan", new DateTime(2026, 4, 2, 0, 0, 0, DateTimeKind.Utc));

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("medicalrecords.record.updated");
        typeName.ShouldBe(typeof(MedicalRecordUpdatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.MedicalRecords.MedicalRecordUpdatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<MedicalRecordUpdatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.RecordId.ShouldBe(domainEvent.RecordId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.RecordType.ShouldBe("Treatment");
        integrationEvent.Title.ShouldBe("Updated plan");
        integrationEvent.RecordDate.ShouldBe(domainEvent.RecordDate);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    private static void AssertCatalogueFieldsPresent(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var field in CatalogueFields)
            names.ShouldContain(field, $"the outbox payload must contain the catalogue field '{field}'");
        names.ShouldNotContain("content", "the record content must not appear in the event (catalogue, section MedicalRecords)");
    }
}
