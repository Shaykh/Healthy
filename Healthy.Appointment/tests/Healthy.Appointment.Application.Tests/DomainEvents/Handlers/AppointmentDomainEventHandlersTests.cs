using System.Text.Json;
using Healthy.Appointment.Application.DomainEvents.Handlers;
using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Appointment.Application.Tests.DomainEvents.Handlers;

/// <summary>
/// Les handlers d'événements de domaine écrivent dans l'outbox (jamais directement sur le bus) et sont appelés par <c>HandleAsync</c>.
/// Les tests figent, pour chacun des 6 événements, la routing key, le nom du type d'événement et le payload complet
/// (champs de <c>docs/events/catalogue-evenements.md</c>, § Appointment, plus <c>OccurredOn</c>).
/// Aucun de ces événements n'a de champ facultatif : le cas des valeurs nulles ne s'applique pas
/// (le motif d'annulation <c>Reason</c> est une chaîne obligatoire, vérifiée avec une valeur vide).
/// </summary>
public class AppointmentDomainEventHandlersTests
{
    private static readonly DateTime Start = new(2026, 5, 4, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = new(2026, 5, 4, 9, 30, 0, DateTimeKind.Utc);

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

    private static AppointmentTime Time(DateTime start, DateTime end) =>
        AppointmentTime.CreateWithoutPastValidation(start, end).Value;

    [Fact]
    public async Task GivenAppointmentCreatedEvent_WhenHandling_ThenEnqueuesAppointmentCreatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new AppointmentCreatedEventHandler(_outboxWriterMock.Object, NullLogger<AppointmentCreatedEventHandler>.Instance);
        var domainEvent = new AppointmentCreatedEvent(Guid.NewGuid(), PatientId.CreateNew(), StaffId.CreateNew(), Time(Start, End));

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("appointment.created");
        typeName.ShouldBe(typeof(AppointmentCreatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Appointment.AppointmentCreatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload, "appointmentId", "patientId", "staffId", "startTime", "endTime");

        var integrationEvent = JsonSerializer.Deserialize<AppointmentCreatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.AppointmentId.ShouldBe(domainEvent.AppointmentId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId.Value);
        integrationEvent.StaffId.ShouldBe(domainEvent.StaffId.Value);
        integrationEvent.StartTime.ShouldBe(Start);
        integrationEvent.EndTime.ShouldBe(End);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenAppointmentConfirmedEvent_WhenHandling_ThenEnqueuesAppointmentConfirmedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new AppointmentConfirmedEventHandler(_outboxWriterMock.Object, NullLogger<AppointmentConfirmedEventHandler>.Instance);
        var domainEvent = new AppointmentConfirmedEvent(Guid.NewGuid(), Guid.NewGuid());

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("appointment.confirmed");
        typeName.ShouldBe(typeof(AppointmentConfirmedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Appointment.AppointmentConfirmedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload, "appointmentId", "patientId");

        var integrationEvent = JsonSerializer.Deserialize<AppointmentConfirmedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.AppointmentId.ShouldBe(domainEvent.AppointmentId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenAppointmentRescheduledEvent_WhenHandling_ThenEnqueuesAppointmentRescheduledWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new AppointmentRescheduledEventHandler(_outboxWriterMock.Object, NullLogger<AppointmentRescheduledEventHandler>.Instance);
        var newStart = Start.AddDays(2);
        var newEnd = End.AddDays(2).AddMinutes(15);
        var domainEvent = new AppointmentRescheduledEvent(Guid.NewGuid(), Guid.NewGuid(), Time(Start, End), Time(newStart, newEnd));

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("appointment.rescheduled");
        typeName.ShouldBe(typeof(AppointmentRescheduledIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Appointment.AppointmentRescheduledIntegrationEvent");
        AssertCatalogueFieldsPresent(payload, "appointmentId", "patientId", "oldStartTime", "oldEndTime", "newStartTime", "newEndTime");

        var integrationEvent = JsonSerializer.Deserialize<AppointmentRescheduledIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.AppointmentId.ShouldBe(domainEvent.AppointmentId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.OldStartTime.ShouldBe(Start);
        integrationEvent.OldEndTime.ShouldBe(End);
        integrationEvent.NewStartTime.ShouldBe(newStart);
        integrationEvent.NewEndTime.ShouldBe(newEnd);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Theory]
    [InlineData("Patient request")]
    [InlineData("")]
    public async Task GivenAppointmentCancelledEvent_WhenHandling_ThenEnqueuesAppointmentCancelledWithFullCataloguePayload(string reason)
    {
        SetupEnqueue();
        var handler = new AppointmentCancelledEventHandler(_outboxWriterMock.Object, NullLogger<AppointmentCancelledEventHandler>.Instance);
        var domainEvent = new AppointmentCancelledEvent(Guid.NewGuid(), Guid.NewGuid(), reason);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("appointment.cancelled");
        typeName.ShouldBe(typeof(AppointmentCancelledIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Appointment.AppointmentCancelledIntegrationEvent");
        AssertCatalogueFieldsPresent(payload, "appointmentId", "patientId", "reason");

        var integrationEvent = JsonSerializer.Deserialize<AppointmentCancelledIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.AppointmentId.ShouldBe(domainEvent.AppointmentId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.Reason.ShouldBe(reason);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenAppointmentCompletedEvent_WhenHandling_ThenEnqueuesAppointmentCompletedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new AppointmentCompletedEventHandler(_outboxWriterMock.Object, NullLogger<AppointmentCompletedEventHandler>.Instance);
        var domainEvent = new AppointmentCompletedEvent(Guid.NewGuid(), Guid.NewGuid());

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("appointment.completed");
        typeName.ShouldBe(typeof(AppointmentCompletedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Appointment.AppointmentCompletedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload, "appointmentId", "patientId");

        var integrationEvent = JsonSerializer.Deserialize<AppointmentCompletedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.AppointmentId.ShouldBe(domainEvent.AppointmentId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenAppointmentNoShowEvent_WhenHandling_ThenEnqueuesAppointmentNoShowWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new AppointmentNoShowEventHandler(_outboxWriterMock.Object, NullLogger<AppointmentNoShowEventHandler>.Instance);
        var domainEvent = new AppointmentNoShowEvent(Guid.NewGuid(), Guid.NewGuid());

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("appointment.noshow");
        typeName.ShouldBe(typeof(AppointmentNoShowIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Appointment.AppointmentNoShowIntegrationEvent");
        AssertCatalogueFieldsPresent(payload, "appointmentId", "patientId");

        var integrationEvent = JsonSerializer.Deserialize<AppointmentNoShowIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.AppointmentId.ShouldBe(domainEvent.AppointmentId);
        integrationEvent.PatientId.ShouldBe(domainEvent.PatientId);
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    // Champs hérités de IntegrationEvent : EventId, OccurredOn et l'enveloppe v2 (catalogue § 3.2, itération 09, D7).
    private static readonly string[] BaseFields =
        ["eventId", "occurredOn", "eventVersion", "producer", "correlationId", "establishmentId", "dataClassification"];

    private static void AssertCatalogueFieldsPresent(string payload, params string[] catalogueFields)
    {
        using var document = JsonDocument.Parse(payload);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var field in catalogueFields.Concat(BaseFields))
            names.ShouldContain(field, $"the outbox payload must contain the catalogue field '{field}'");
        names.Count.ShouldBe(catalogueFields.Length + BaseFields.Length, "the outbox payload must not contain fields absent from the catalogue");
    }
}
