using Healthy.Notification.Application.Sms;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Sms;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// SMS de la plateforme (itération 13, D8, CT-13-020) sur le courtier et la base réels : projection du téléphone, SMS aux deux numéros d'un changement de numéro, SMS de
/// suppression demandée puis effective (puis purge du contact), aucun SMS en double quand l'événement est livré deux fois (deux <c>MessageId</c>, même <c>EventId</c>),
/// aucun numéro ni texte dans <c>sms_log</c>, reprise puis file morte en cas d'échec d'envoi. L'envoi passe par le simulateur en mémoire (<c>Sms:Provider</c> = <c>Simulator</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SmsConsumersTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string OldPhone = "+2250700000001";
    private const string NewPhone = "+2250700000002";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static Task<IReadOnlyList<SmsMessage>> SentAsync(NotificationScenario scenario) =>
        scenario.WithScopeAsync(sp => Task.FromResult(sp.GetRequiredService<SimulatorSmsSender>().Sent));

    /// <summary>Attend (15 s au plus) que la condition soit vraie : les compteurs d'acquittement de la console RabbitMQ sont échantillonnés et peuvent précéder l'effet.</summary>
    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition not met within the timeout.");
            await Task.Delay(100);
        }
    }

    private static async Task<IReadOnlyList<SmsMessage>> WaitForSentAsync(NotificationScenario scenario, int expected)
    {
        await EventuallyAsync(async () => (await SentAsync(scenario)).Count >= expected);
        return await SentAsync(scenario);
    }

    private static async Task RegisterAsync(NotificationScenario scenario, Guid patientId, string phone)
    {
        await scenario.PublishAsync("patient.registered",
            new PatientRegisteredIntegrationEvent { PatientId = patientId, KeycloakUserId = "kc-1", Channel = "app", Phone = phone }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.registered", 1, Timeout);
        await EventuallyAsync(() => scenario.WithDbAsync(db => db.PatientContacts.AnyAsync(c => c.Id == patientId)));
    }

    [Fact]
    public async Task Given_PatientRegistered_When_Consumed_Then_PhoneIsProjectedAndNoWelcomeSmsIsSent()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();

        await RegisterAsync(scenario, patientId, OldPhone);

        (await scenario.WithDbAsync(db => db.PatientContacts.Where(c => c.Id == patientId).Select(c => c.Phone).SingleAsync())).ShouldBe(OldPhone);
        (await SentAsync(scenario)).ShouldBeEmpty();
        (await scenario.WithDbAsync(db => db.SmsLogs.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Given_PhoneChanged_When_EventDeliveredTwice_Then_OneSmsPerNumberAndTheContactHoldsTheNewNumber()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();
        await RegisterAsync(scenario, patientId, OldPhone);

        var changed = new PatientPhoneChangedIntegrationEvent { PatientId = patientId, OldPhone = OldPhone, NewPhone = NewPhone, ChangedAt = DateTime.UtcNow.AddSeconds(1) };
        await scenario.PublishAsync("patient.phone-changed", changed, Guid.NewGuid().ToString());
        await scenario.PublishAsync("patient.phone-changed", changed, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.phone-changed", 2, Timeout);

        var sent = await WaitForSentAsync(scenario, 2);
        sent.Count.ShouldBe(2);
        sent.Select(m => m.To).ShouldBe([OldPhone, NewPhone], ignoreOrder: true);
        sent.Single(m => m.To == OldPhone).Text.ShouldBe(SmsTemplates.PhoneChangedOld());
        sent.Single(m => m.To == NewPhone).Text.ShouldBe(SmsTemplates.PhoneChangedNew());
        await EventuallyAsync(async () => await scenario.WithDbAsync(db => db.PatientContacts.AnyAsync(c => c.Id == patientId && c.Phone == NewPhone)));
        var logs = await scenario.WithDbAsync(db => db.SmsLogs.ToListAsync());
        logs.Count.ShouldBe(2);
        logs.ShouldAllBe(l => l.MaskedPhone.StartsWith("+***") && !l.MaskedPhone.Contains("070000") && l.Status == "sent");
    }

    [Fact]
    public async Task Given_DeletionRequested_When_EventDeliveredTwice_Then_SingleSmsWithTheEffectiveDate()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();
        await RegisterAsync(scenario, patientId, OldPhone);
        var requested = new PatientDeletionRequestedIntegrationEvent { PatientId = patientId, RequestedAt = DateTime.UtcNow, EffectiveAt = new DateTime(2027, 1, 13, 8, 0, 0, DateTimeKind.Utc) };

        await scenario.PublishAsync("patient.deletion-requested", requested, Guid.NewGuid().ToString());
        await scenario.PublishAsync("patient.deletion-requested", requested, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.deletion-requested", 2, Timeout);

        var sms = (await WaitForSentAsync(scenario, 1)).ShouldHaveSingleItem();
        sms.To.ShouldBe(OldPhone);
        sms.Text.ShouldContain("13/01/2027");
    }

    [Fact]
    public async Task Given_AccountDeleted_When_EventDeliveredTwice_Then_ConfirmationSmsThenContactPurgedAndNoSecondSms()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();
        await RegisterAsync(scenario, patientId, OldPhone);
        var deleted = new PatientAccountDeletedIntegrationEvent { PatientId = patientId };

        await scenario.PublishAsync("patient.account-deleted", deleted, Guid.NewGuid().ToString());
        await scenario.PublishAsync("patient.account-deleted", deleted, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.account-deleted", 2, Timeout);

        var sms = (await WaitForSentAsync(scenario, 1)).ShouldHaveSingleItem();
        sms.To.ShouldBe(OldPhone);
        sms.Text.ShouldBe(SmsTemplates.AccountDeleted());
        await EventuallyAsync(() => scenario.WithDbAsync(db => db.PatientContacts.AnyAsync(c => c.Id == patientId && c.DeletedAt != null && c.Phone == "")));
        (await scenario.WithDbAsync(db => db.SmsLogs.CountAsync(l => l.PatientId == patientId))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ContactPurged_When_RegisteredOrPhoneChangedArrivesLate_Then_NoContactIsRecreatedAndNoSmsIsSent()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        var patientId = Guid.NewGuid();
        await RegisterAsync(scenario, patientId, OldPhone);
        await scenario.PublishAsync("patient.account-deleted", new PatientAccountDeletedIntegrationEvent { PatientId = patientId }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.account-deleted", 1, Timeout);
        await EventuallyAsync(() => scenario.WithDbAsync(db => db.PatientContacts.AnyAsync(c => c.Id == patientId && c.DeletedAt != null)));
        (await WaitForSentAsync(scenario, 1)).Count.ShouldBe(1);

        // Rejeux tardifs depuis la file morte, après la purge.
        await scenario.PublishAsync("patient.registered",
            new PatientRegisteredIntegrationEvent { PatientId = patientId, KeycloakUserId = "kc-1", Channel = "app", Phone = OldPhone, OccurredOn = DateTime.UtcNow.AddMinutes(1) }, Guid.NewGuid().ToString());
        await scenario.PublishAsync("patient.phone-changed",
            new PatientPhoneChangedIntegrationEvent { PatientId = patientId, OldPhone = OldPhone, NewPhone = NewPhone, ChangedAt = DateTime.UtcNow.AddMinutes(1) }, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.registered", 2, Timeout);
        await scenario.WaitForAcknowledgementAsync("notification.patient.phone-changed", 1, Timeout);

        var contact = await scenario.WithDbAsync(db => db.PatientContacts.SingleAsync(c => c.Id == patientId));
        contact.IsPurged.ShouldBeTrue();
        contact.Phone.ShouldBeEmpty();
        (await SentAsync(scenario)).Count.ShouldBe(1);
    }
    [Fact]
    public async Task Given_DeletionRequestedBeforeRegistration_When_Consumed_Then_NoSmsIsSentWhileTheContactIsMissing()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit);
        await scenario.PublishAsync("patient.deletion-requested",
            new PatientDeletionRequestedIntegrationEvent { PatientId = Guid.NewGuid(), EffectiveAt = DateTime.UtcNow.AddDays(30) }, Guid.NewGuid().ToString());

        // Contact absent : l'échec est transitoire (reprise différée) ; aucun SMS n'est envoyé tant que la projection manque.
        await Task.Delay(TimeSpan.FromSeconds(3));
        (await SentAsync(scenario)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SmsProviderDown_When_DeletionRequestedIsConsumed_Then_RetriedThenDeadLetteredWithoutLogOrSms()
    {
        await using var scenario = await NotificationScenario.StartAsync(postgres, rabbit, services =>
        {
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender, FailingSmsSender>();
            FastRetry(services);
        });
        var patientId = Guid.NewGuid();
        await RegisterAsync(scenario, patientId, OldPhone);

        await scenario.PublishAsync("patient.deletion-requested",
            new PatientDeletionRequestedIntegrationEvent { PatientId = patientId, EffectiveAt = DateTime.UtcNow.AddDays(30) }, Guid.NewGuid().ToString());

        var dead = await scenario.Client.GetMessageAsync(NotificationScenario.DeadLetterQueue("notification.patient.deletion-requested"), Timeout);
        dead.ShouldNotBeNull();
        (await scenario.WithScopeAsync(sp => Task.FromResult(((FailingSmsSender)sp.GetRequiredService<ISmsSender>()).Attempts))).ShouldBeGreaterThanOrEqualTo(2);
        (await scenario.WithDbAsync(db => db.SmsLogs.CountAsync())).ShouldBe(0);
    }

    /// <summary>Une seule reprise à 200 ms pour atteindre la file morte sans attendre les paliers par défaut (5 s, 30 s, 2 min).</summary>
    private static void FastRetry(IServiceCollection services)
    {
        var original = services.Where(d => d.ServiceType == typeof(IntegrationEventConsumerOptions)).Select(d => (IntegrationEventConsumerOptions)d.ImplementationInstance!).Single();
        services.RemoveAll<IntegrationEventConsumerOptions>();
        services.AddSingleton(new IntegrationEventConsumerOptions
        {
            Subscriptions = original.Subscriptions,
            MaxRetryCount = 1,
            RetryDelays = [TimeSpan.FromMilliseconds(200)],
            UseDeadLetterQueue = original.UseDeadLetterQueue,
            DeadLetterQueueSuffix = original.DeadLetterQueueSuffix,
            UseIdempotency = original.UseIdempotency,
            ProcessedMessageStoreType = original.ProcessedMessageStoreType
        });
    }

    private sealed class FailingSmsSender : ISmsSender
    {
        private int _attempts;

        public int Attempts => _attempts;

        public Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _attempts);
            throw new InvalidOperationException("SMS provider unavailable (test).");
        }
    }
}
