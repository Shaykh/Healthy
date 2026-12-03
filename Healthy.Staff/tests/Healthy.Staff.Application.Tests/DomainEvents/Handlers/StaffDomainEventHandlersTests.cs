using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.DomainEvents.Handlers;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Staff.Application.Tests.DomainEvents.Handlers;

/// <summary>
/// Les handlers d'événements de domaine écrivent dans l'outbox (jamais directement sur le bus) et sont appelés par <c>HandleAsync</c>.
/// Les tests figent la routing key, le nom du type d'événement et le payload complet
/// (champs de <c>docs/events/catalogue-evenements.md</c>, § Staff).
/// </summary>
public class StaffDomainEventHandlersTests
{
    private static readonly string[] CatalogueFields =
    [
        "staffId", "firstName", "lastName", "employeeNumber", "staffType", "role", "department",
        "specialties", "schedule", "email", "phoneNumber"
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

    private static IReadOnlyList<StaffScheduleEntry> Schedule() =>
    [
        new StaffScheduleEntry { DayOfWeek = 1, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 30) },
        new StaffScheduleEntry { DayOfWeek = 3, StartTime = new TimeOnly(8, 15), EndTime = new TimeOnly(12, 0) }
    ];

    [Fact]
    public async Task GivenStaffCreatedEvent_WhenHandling_ThenEnqueuesStaffCreatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new StaffCreatedEventHandler(_outboxWriterMock.Object, NullLogger<StaffCreatedEventHandler>.Instance);
        var domainEvent = new StaffCreatedEvent(
            Guid.NewGuid(), "Jane", "Smith", "EMP-2025-00001", StaffType.Medical, "Doctor", "Cardiology",
            ["Cardiology", "Echography"], Schedule(), "jane@example.com", "+1234567890");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("staff.staff.created");
        typeName.ShouldBe(typeof(StaffCreatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Staff.StaffCreatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<StaffCreatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.StaffId.ShouldBe(domainEvent.StaffId);
        integrationEvent.FirstName.ShouldBe("Jane");
        integrationEvent.LastName.ShouldBe("Smith");
        integrationEvent.EmployeeNumber.ShouldBe("EMP-2025-00001");
        integrationEvent.StaffType.ShouldBe("Medical");
        integrationEvent.Role.ShouldBe("Doctor");
        integrationEvent.Department.ShouldBe("Cardiology");
        integrationEvent.Specialties.ShouldBe(["Cardiology", "Echography"]);
        AssertSchedule(integrationEvent.Schedule);
        integrationEvent.Email.ShouldBe("jane@example.com");
        integrationEvent.PhoneNumber.ShouldBe("+1234567890");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenStaffUpdatedEvent_WhenHandling_ThenEnqueuesStaffUpdatedWithFullCataloguePayload()
    {
        SetupEnqueue();
        var handler = new StaffUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<StaffUpdatedEventHandler>.Instance);
        var domainEvent = new StaffUpdatedEvent(
            Guid.NewGuid(), "John", "Doe", "EMP-2025-00002", StaffType.NonMedical, "Receptionist", "Admissions",
            ["Reception"], Schedule(), "john@example.com", "+33600000000");

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var (routingKey, typeName, payload) = CapturedEnqueue();
        routingKey.ShouldBe("staff.staff.updated");
        typeName.ShouldBe(typeof(StaffUpdatedIntegrationEvent).FullName);
        typeName.ShouldBe("Healthy.Shared.IntegrationEvents.Staff.StaffUpdatedIntegrationEvent");
        AssertCatalogueFieldsPresent(payload);

        var integrationEvent = JsonSerializer.Deserialize<StaffUpdatedIntegrationEvent>(payload, IntegrationEventJson.Options)!;
        integrationEvent.StaffId.ShouldBe(domainEvent.StaffId);
        integrationEvent.FirstName.ShouldBe("John");
        integrationEvent.LastName.ShouldBe("Doe");
        integrationEvent.EmployeeNumber.ShouldBe("EMP-2025-00002");
        integrationEvent.StaffType.ShouldBe("NonMedical");
        integrationEvent.Role.ShouldBe("Receptionist");
        integrationEvent.Department.ShouldBe("Admissions");
        integrationEvent.Specialties.ShouldBe(["Reception"]);
        AssertSchedule(integrationEvent.Schedule);
        integrationEvent.Email.ShouldBe("john@example.com");
        integrationEvent.PhoneNumber.ShouldBe("+33600000000");
        integrationEvent.OccurredOn.ShouldBe(domainEvent.OccurredOn);
    }

    [Fact]
    public async Task GivenStaffCreatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullAndListsEmptyInPayload()
    {
        SetupEnqueue();
        var handler = new StaffCreatedEventHandler(_outboxWriterMock.Object, NullLogger<StaffCreatedEventHandler>.Instance);
        var domainEvent = new StaffCreatedEvent(
            Guid.NewGuid(), "Jane", "Smith", "EMP-2025-00003", StaffType.NonMedical, "Clerk", null, [], [], null, null);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var integrationEvent = JsonSerializer.Deserialize<StaffCreatedIntegrationEvent>(CapturedEnqueue().Payload, IntegrationEventJson.Options)!;
        integrationEvent.Department.ShouldBeNull();
        integrationEvent.Email.ShouldBeNull();
        integrationEvent.PhoneNumber.ShouldBeNull();
        integrationEvent.Specialties.ShouldBeEmpty();
        integrationEvent.Schedule.ShouldBeEmpty();
    }

    [Fact]
    public async Task GivenStaffUpdatedEventWithoutOptionalFields_WhenHandling_ThenOptionalFieldsAreNullAndListsEmptyInPayload()
    {
        SetupEnqueue();
        var handler = new StaffUpdatedEventHandler(_outboxWriterMock.Object, NullLogger<StaffUpdatedEventHandler>.Instance);
        var domainEvent = new StaffUpdatedEvent(
            Guid.NewGuid(), "John", "Doe", "EMP-2025-00004", StaffType.NonMedical, "Clerk", null, [], [], null, null);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        var integrationEvent = JsonSerializer.Deserialize<StaffUpdatedIntegrationEvent>(CapturedEnqueue().Payload, IntegrationEventJson.Options)!;
        integrationEvent.StaffId.ShouldBe(domainEvent.StaffId);
        integrationEvent.EmployeeNumber.ShouldBe("EMP-2025-00004");
        integrationEvent.StaffType.ShouldBe("NonMedical");
        integrationEvent.Role.ShouldBe("Clerk");
        integrationEvent.Department.ShouldBeNull();
        integrationEvent.Email.ShouldBeNull();
        integrationEvent.PhoneNumber.ShouldBeNull();
        integrationEvent.Specialties.ShouldBeEmpty();
        integrationEvent.Schedule.ShouldBeEmpty();
    }

    private static void AssertSchedule(IReadOnlyList<StaffScheduleEntryDto> schedule)
    {
        schedule.Count.ShouldBe(2);
        schedule[0].DayOfWeek.ShouldBe(1);
        schedule[0].StartTime.ShouldBe("09:00");
        schedule[0].EndTime.ShouldBe("17:30");
        schedule[1].DayOfWeek.ShouldBe(3);
        schedule[1].StartTime.ShouldBe("08:15");
        schedule[1].EndTime.ShouldBe("12:00");
    }

    private static void AssertCatalogueFieldsPresent(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var field in CatalogueFields)
            names.ShouldContain(field, $"the outbox payload must contain the catalogue field '{field}'");
    }
}
