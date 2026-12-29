using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Sms;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// Messages de paiement (itération 17, D12) sur le courtier et la base réels, service sous <c>healthy_app</c> : remboursement par SMS et dans l'application, échec dans
/// l'application seulement, rejeu.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PaymentConsumersTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string Phone = "+2250700000011";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition not reached.");
            await Task.Delay(100);
        }
    }

    [Fact]
    public async Task Given_RefundAndFailure_When_Replayed_Then_OneSmsAndOneNotificationEach()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit, _ => { }, useApplicationRole: true);
        var (patient, appointment) = (Guid.NewGuid(), Guid.NewGuid());
        await scenario.PublishAsync("patient.registered",
            new PatientRegisteredIntegrationEvent { PatientId = patient, KeycloakUserId = "kc", Channel = "app", Phone = Phone }, Guid.NewGuid().ToString());
        await EventuallyAsync(() => scenario.WithDbAsync(db => db.PatientContacts.AnyAsync(c => c.Id == patient)));
        var refunded = new PaymentRefundedIntegrationEvent
        {
            PaymentId = Guid.NewGuid(),
            RefundId = Guid.NewGuid(),
            AppointmentId = appointment,
            Code = "RDV-TEST1",
            PatientId = patient,
            BookedByPatientId = patient,
            AmountXof = 15000,
            Cause = "cancellation"
        };
        var failed = new PaymentFailedIntegrationEvent
        {
            PaymentId = Guid.NewGuid(),
            AppointmentId = appointment,
            Code = "RDV-TEST1",
            PatientId = patient,
            BookedByPatientId = patient,
            ReasonCode = "declined"
        };

        foreach (var _ in Enumerable.Range(0, 2))
        {
            await scenario.PublishAsync("payment.refunded", refunded, Guid.NewGuid().ToString());
            await scenario.PublishAsync("payment.failed", failed, Guid.NewGuid().ToString());
        }

        await scenario.WaitForAcknowledgementAsync("notification.payment.refunded", 2, Timeout);
        await scenario.WaitForAcknowledgementAsync("notification.payment.failed", 2, Timeout);

        var sent = await scenario.WithScopeAsync(sp => Task.FromResult(sp.GetRequiredService<SimulatorSmsSender>().Sent));
        sent.ShouldHaveSingleItem().Text.ShouldContain("15 000 FCFA");
        var notifications = await scenario.WithScopeAsync(async sp =>
        {
            using var _ = sp.GetRequiredService<IEstablishmentContextAccessor>().Use(null, patient);
            return await sp.GetRequiredService<NotificationDbContext>().AppNotifications.AsNoTracking().ToListAsync();
        });
        notifications.Select(n => n.Kind).ShouldBe(["payment_refunded", "payment_failed"], ignoreOrder: true);
        var scheduled = await scenario.WithDbAsync(db => db.ScheduledNotifications.AsNoTracking().Where(n => n.AppointmentId == appointment).ToListAsync());
        scheduled.ShouldAllBe(n => n.Status == ScheduledStatus.Sent && n.AmountXof == null);
    }
}
