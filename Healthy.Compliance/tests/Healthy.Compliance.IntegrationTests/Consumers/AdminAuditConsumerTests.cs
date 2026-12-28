using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Shouldly;
using static Healthy.Compliance.IntegrationTests.Infrastructure.ComplianceTestSupport;

namespace Healthy.Compliance.IntegrationTests.Consumers;

/// <summary>
/// D14 : consommation de <c>staff.admin-action-recorded</c>, <c>directory.admin-action-recorded</c>, <c>patient.admin-action-recorded</c> <c>payment.admin-action-recorded</c> et <c>appointment.admin-action-recorded</c> vers <c>admin_audit_log</c>.
/// L'API réelle démarre sur un exchange unique ; les messages sont publiés bruts au format producteur. Une livraison répétée
/// (même <c>EventId</c>, <c>MessageId</c> différents) n'écrit qu'une ligne.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AdminAuditConsumerTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <summary>Un cas par abonnement : routing key, file de consommation, source attendue.</summary>
    public static TheoryData<string, string, string> Subscriptions => new()
    {
        { "staff.admin-action-recorded", "compliance.staff.admin-action-recorded", "staff" },
        { "directory.admin-action-recorded", "compliance.directory.admin-action-recorded", "directory" },
        { "patient.admin-action-recorded", "compliance.patient.admin-action-recorded", "patient" },
        { "payment.admin-action-recorded", "compliance.payment.admin-action-recorded", "payment" },
        { "appointment.admin-action-recorded", "compliance.appointment.admin-action-recorded", "appointment" }
    };

    /// <summary>Chaque événement livré deux fois ne produit qu'une ligne d'audit, avec les champs de l'événement.</summary>
    [Theory]
    [MemberData(nameof(Subscriptions))]
    public async Task Given_SameEventDeliveredTwice_When_Consumed_Then_SingleAuditRow(string routingKey, string queue, string source)
    {
        var names = MessagingTestNames.Create();
        var connection = await postgres.CreateDatabaseAsync("compliance_consumer_it");
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        using var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        await client.CleanupAsync(names.Exchange, "compliance.staff.admin-action-recorded", "compliance.directory.admin-action-recorded", "compliance.patient.admin-action-recorded", "compliance.payment.admin-action-recorded", "compliance.appointment.admin-action-recorded");

        await using var factory = new ComplianceApiFactory(connection, rabbit.ConnectionString, names.Exchange);
        using var httpClient = factory.CreateClient();
        try
        {
            var integrationEvent = NewEvent(routingKey);
            await client.PublishRawAsync(names.Exchange, routingKey, IntegrationEventPayload.Serialize(integrationEvent), Guid.NewGuid().ToString());
            await client.PublishRawAsync(names.Exchange, routingKey, IntegrationEventPayload.Serialize(integrationEvent), Guid.NewGuid().ToString());
            await management.WaitForAcknowledgementAsync(queue, Timeout, expectedAcks: 2);

            (await ScalarAsync<long>(connection, "SELECT count(*) FROM admin_audit_log WHERE source = @s", ("s", source))).ShouldBe(1);
            (await ScalarAsync<string>(connection, "SELECT action FROM admin_audit_log WHERE source = @s", ("s", source))).ShouldBe("verify");
            (await ScalarAsync<string>(connection, "SELECT actor_id FROM admin_audit_log WHERE source = @s", ("s", source))).ShouldBe("kc-actor");
        }
        finally
        {
            await client.CleanupAsync(names.Exchange, "compliance.staff.admin-action-recorded", "compliance.directory.admin-action-recorded", "compliance.patient.admin-action-recorded", "compliance.payment.admin-action-recorded", "compliance.appointment.admin-action-recorded");
        }
    }

    private static object NewEvent(string routingKey) => routingKey == "appointment.admin-action-recorded"
        ? new Healthy.Shared.IntegrationEvents.Appointment.AppointmentAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-actor",
            ActorRoles = ["support"],
            Action = "verify",
            SubjectKind = "patient",
            SubjectId = Guid.NewGuid().ToString(),
            OccurredAt = DateTime.UtcNow,
            Producer = "appointment"
        }
        : routingKey == "payment.admin-action-recorded"
        ? new PaymentAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-actor",
            ActorRoles = ["platform_admin"],
            Action = "verify",
            SubjectKind = "payment",
            SubjectId = Guid.NewGuid().ToString(),
            OccurredAt = DateTime.UtcNow,
            Producer = "payment"
        }
        : routingKey == "patient.admin-action-recorded"
        ? new PatientAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-actor",
            ActorRoles = ["support"],
            Action = "verify",
            SubjectKind = "patient",
            SubjectId = Guid.NewGuid().ToString(),
            Reason = "Identity checked",
            OccurredAt = DateTime.UtcNow,
            Producer = "patient"
        }
        : routingKey == "staff.admin-action-recorded"
        ? new StaffAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-actor",
            ActorRoles = ["verifier"],
            Action = "verify",
            SubjectKind = "professional",
            SubjectId = Guid.NewGuid().ToString(),
            Reason = "Dossier complet",
            OccurredAt = DateTime.UtcNow,
            Producer = "staff"
        }
        : new DirectoryAdminActionRecordedIntegrationEvent
        {
            ActorId = "kc-actor",
            ActorRoles = ["verifier"],
            Action = "verify",
            SubjectKind = "establishment",
            SubjectId = Guid.NewGuid().ToString(),
            Reason = "Dossier complet",
            OccurredAt = DateTime.UtcNow,
            Producer = "directory"
        };
}
