using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// Tests d'intégration de l'idempotence des huit consommateurs de Notification (itération 02, CT-02-004 et CT-02-006).
/// Chaque test démarre l'API réelle sur une base migrée et un exchange unique, publie des messages bruts au format producteur,
/// attend l'acquittement par le consommateur (délai de 15 s), puis vérifie la base du service.
/// </summary>
/// <remarks>
/// CT-02-005 (échec de validation vers la DLQ) n'a pas de cas côté Notification : aucun gestionnaire n'y renvoie d'erreur de validation
/// (la création d'une notification ne valide rien) ; le cas est couvert pour Billing et MedicalRecords.
/// </remarks>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class NotificationIdempotencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>Un cas par abonnement : clé de routage, file de consommation.</summary>
    public static TheoryData<string, string> Subscriptions => new()
    {
        { "patient.created", "notification.patient.created" },
        { "billing.invoice.created", "notification.billing.invoice.created" },
        { "appointment.cancelled", "notification.appointment.cancelled" },
        { "appointment.completed", "notification.appointment.completed" },
        { "appointment.created", "notification.appointment.created" },
        { "appointment.confirmed", "notification.appointment.confirmed" },
        { "appointment.rescheduled", "notification.appointment.rescheduled" },
        { "appointment.noshow", "notification.appointment.noshow" }
    };

    /// <summary>
    /// CT-02-004 : chaque événement livré deux fois (même <c>EventId</c>, deux <c>MessageId</c> différents) ne crée qu'une notification.
    /// Le claim par <c>MessageId</c> ne protège pas ici : seule l'idempotence métier (D1, <c>SourceEventId</c>) peut l'assurer (défaut 2.5).
    /// </summary>
    [Theory]
    [MemberData(nameof(Subscriptions))]
    public async Task Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleNotification(string routingKey, string queue)
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();
        var integrationEvent = NewEvent(routingKey, patientId);

        await scenario.PublishAsync(routingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.PublishAsync(routingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(queue, 2, Timeout);

        var notifications = await CountNotificationsAsync(scenario, patientId);
        notifications.ShouldBe(1, $"the event '{routingKey}' delivered twice must produce exactly one notification (defect 2.5)");
    }

    /// <summary>
    /// CT-02-006 : le même message (même <c>MessageId</c>) livré avant puis après un redémarrage du service ne crée qu'une notification.
    /// Aujourd'hui Notification utilise le store en mémoire : le claim est perdu au redémarrage (défaut 2.2).
    /// </summary>
    [Fact]
    public async Task Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_SingleNotification()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        const string routingKey = "patient.created";
        const string queue = "notification.patient.created";
        var patientId = Guid.NewGuid();
        var integrationEvent = NewEvent(routingKey, patientId);
        var messageId = Guid.NewGuid().ToString();

        await scenario.PublishAsync(routingKey, integrationEvent, messageId);
        await scenario.WaitForAcknowledgementAsync(queue, 1, Timeout);

        await scenario.RestartServiceAsync();

        await scenario.PublishAsync(routingKey, integrationEvent, messageId);
        await scenario.WaitForAcknowledgementAsync(queue, 2, Timeout);

        var notifications = await CountNotificationsAsync(scenario, patientId);
        notifications.ShouldBe(1, "the processed-message store must survive a restart (defect 2.2: in-memory store)");
    }

    /// <summary>Construit l'événement de la clé de routage donnée, ciblant <paramref name="patientId"/> (toutes les notifications ciblent le patient).</summary>
    private static object NewEvent(string routingKey, Guid patientId)
    {
        var entityId = Guid.NewGuid();
        var start = DateTime.UtcNow.AddDays(1);
        return routingKey switch
        {
            "patient.created" => new PatientCreatedIntegrationEvent { PatientId = patientId, FirstName = "Awa", LastName = "Diop" },
            "billing.invoice.created" => new InvoiceCreatedIntegrationEvent
            {
                InvoiceId = entityId, PatientId = patientId, InvoiceNumber = "INV-2026-00001", Status = "Draft",
                Amount = 10m, Currency = "USD", IssueDate = DateOnly.FromDateTime(DateTime.UtcNow)
            },
            "appointment.cancelled" => new AppointmentCancelledIntegrationEvent { AppointmentId = entityId, PatientId = patientId, Reason = "Test" },
            "appointment.completed" => new AppointmentCompletedIntegrationEvent { AppointmentId = entityId, PatientId = patientId },
            "appointment.created" => new AppointmentCreatedIntegrationEvent
            {
                AppointmentId = entityId, PatientId = patientId, StaffId = Guid.NewGuid(), StartTime = start, EndTime = start.AddMinutes(30)
            },
            "appointment.confirmed" => new AppointmentConfirmedIntegrationEvent { AppointmentId = entityId, PatientId = patientId },
            "appointment.rescheduled" => new AppointmentRescheduledIntegrationEvent
            {
                AppointmentId = entityId, PatientId = patientId, OldStartTime = start, OldEndTime = start.AddMinutes(30),
                NewStartTime = start.AddDays(1), NewEndTime = start.AddDays(1).AddMinutes(30)
            },
            "appointment.noshow" => new AppointmentNoShowIntegrationEvent { AppointmentId = entityId, PatientId = patientId },
            _ => throw new ArgumentOutOfRangeException(nameof(routingKey), routingKey, "Unknown routing key.")
        };
    }

    private static Task<int> CountNotificationsAsync(NotificationScenario scenario, Guid patientId) =>
        scenario.WithDbAsync(db => db.Notifications.IgnoreQueryFilters().CountAsync(notification => notification.TargetId == patientId));
}
