using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.Infrastructure.Sms;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// Notifications de rendez-vous (D11, CT-16-010 et CT-16-011) sur le courtier et la base réels, service sous <c>healthy_app</c> : SMS et notification de l'application,
/// rejeu, rappels à horloge décalée, préférence lue à l'envoi, annulation, échec d'envoi.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AppointmentConsumersTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string Phone = "+2250700000009";
    private const string Sentinel = "SENTINELCARDIO";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private sealed class ShiftedClock : TimeProvider
    {
        public DateTimeOffset? Frozen { get; set; }

        public override DateTimeOffset GetUtcNow() => Frozen ?? DateTimeOffset.UtcNow;
    }

    private sealed record Booking(Guid Patient, Guid Professional, Guid Site, Guid Appointment, DateTime Start)
    {
        /// <summary>Événement publié : un rejeu le republie à l'identique (même <c>EventId</c>, même <c>OccurredOn</c>), comme l'outbox.</summary>
        public AppointmentBookedIntegrationEvent Booked { get; init; } = null!;
    }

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

    private static Task<IReadOnlyList<SmsMessage>> SentAsync(NotificationScenario scenario) =>
        scenario.WithScopeAsync(sp => Task.FromResult(sp.GetRequiredService<SimulatorSmsSender>().Sent));

    private static Task<int> RunDueAsync(NotificationScenario scenario) =>
        scenario.WithScopeAsync(sp => sp.GetRequiredService<INotificationDelivery>().RunDueAsync());

    private static Task<List<ScheduledNotification>> ScheduledAsync(NotificationScenario scenario, Guid appointment) =>
        scenario.WithDbAsync(db => db.ScheduledNotifications.AsNoTracking().Where(n => n.AppointmentId == appointment).OrderBy(n => n.DueAt).ToListAsync());

    private Task<NotificationScenario> StartAsync(ShiftedClock clock, Action<IServiceCollection>? more = null) =>
        NotificationScenario.StartAsync(postgres, rabbit, services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            more?.Invoke(services);
        }, useApplicationRole: true);

    private static async Task<Booking> BookAsync(NotificationScenario scenario)
    {
        var day = DateTime.UtcNow.Date.AddDays(5);
        var booking = new Booking(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.SpecifyKind(day.AddHours(10), DateTimeKind.Utc));
        await scenario.PublishAsync("patient.registered",
            new PatientRegisteredIntegrationEvent { PatientId = booking.Patient, KeycloakUserId = "kc", Channel = "app", Phone = Phone }, Guid.NewGuid().ToString());
        await scenario.PublishAsync("directory.site-changed", new SiteChangedIntegrationEvent { SiteId = booking.Site, Name = "Clinique Test" }, Guid.NewGuid().ToString());
        await scenario.PublishAsync("staff.professional-profile-changed",
            new ProfessionalProfileChangedIntegrationEvent { ProfessionalId = booking.Professional, DisplayName = "Dr Awa", SpecialtyCodes = [Sentinel], Profession = Sentinel, Bio = Sentinel },
            Guid.NewGuid().ToString());
        await EventuallyAsync(() => scenario.WithDbAsync(async db =>
            await db.PatientContacts.AnyAsync(c => c.Id == booking.Patient)
            && await db.DisplayNames.AnyAsync(n => n.Id == booking.Site) && await db.DisplayNames.AnyAsync(n => n.Id == booking.Professional)));
        booking = booking with
        {
            Booked = new AppointmentBookedIntegrationEvent
            {
                AppointmentId = booking.Appointment,
                Code = "RDV-TEST1",
                PatientId = booking.Patient,
                BookedByPatientId = booking.Patient,
                ProfessionalId = booking.Professional,
                SiteId = booking.Site,
                ActId = Guid.NewGuid(),
                Start = booking.Start
            }
        };
        await PublishBookedAsync(scenario, booking);
        return booking;
    }

    private static Task PublishBookedAsync(NotificationScenario scenario, Booking booking) =>
        scenario.PublishAsync("appointment.booked", booking.Booked, Guid.NewGuid().ToString());

    [Fact]
    public async Task Given_Booking_When_ConsumedTwiceThenCancelled_Then_OneSmsEachOneNotificationEachAndRemindersCancelled()
    {
        var clock = new ShiftedClock();
        await using var scenario = await StartAsync(clock);
        var booking = await BookAsync(scenario);
        await EventuallyAsync(async () => (await SentAsync(scenario)).Count == 1);
        await PublishBookedAsync(scenario, booking);
        await scenario.WaitForAcknowledgementAsync("notification.appointment.booked", 2, Timeout);

        (await ScheduledAsync(scenario, booking.Appointment)).Count(n => n.Kind == NotificationKinds.Reminder).ShouldBe(2);

        await scenario.PublishAsync("appointment.cancelled.v2", new AppointmentCancelledV2IntegrationEvent
        {
            AppointmentId = booking.Appointment,
            Code = "RDV-TEST1",
            PatientId = booking.Patient,
            BookedByPatientId = booking.Patient,
            ProfessionalId = booking.Professional,
            SiteId = booking.Site,
            Start = booking.Start,
            CancelledBy = "patient"
        }, Guid.NewGuid().ToString());
        await EventuallyAsync(async () => (await ScheduledAsync(scenario, booking.Appointment)).Any(n => n.Kind == NotificationKinds.Cancellation && n.Status == ScheduledStatus.Sent));

        var sent = await SentAsync(scenario);
        sent.Count.ShouldBe(2);
        sent.ShouldAllBe(m => m.To == Phone && m.Text.Length <= 160 && !m.Text.Contains(Sentinel));
        (await ScheduledAsync(scenario, booking.Appointment)).Where(n => n.Kind == NotificationKinds.Reminder).ShouldAllBe(n => n.Status == ScheduledStatus.Cancelled);
        var notifications = await scenario.WithScopeAsync(async sp =>
        {
            using var _ = sp.GetRequiredService<Healthy.Shared.Application.Establishments.IEstablishmentContextAccessor>().Use(null, booking.Patient);
            return await sp.GetRequiredService<Healthy.Notification.Infrastructure.Persistence.NotificationDbContext>().AppNotifications.AsNoTracking().ToListAsync();
        });
        notifications.Count.ShouldBe(2);
        notifications.Select(n => n.Body).ShouldBe(sent.Select(m => m.Text), ignoreOrder: true);

        clock.Frozen = booking.Start.AddHours(-1);
        await RunDueAsync(scenario);
        (await SentAsync(scenario)).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_RemindersScheduled_When_ClockAdvances_Then_SentWhenDueAndThePreferenceIsReadAtSendTime()
    {
        var clock = new ShiftedClock();
        await using var scenario = await StartAsync(clock);
        var booking = await BookAsync(scenario);
        await EventuallyAsync(async () => (await SentAsync(scenario)).Count == 1);
        var reminders = (await ScheduledAsync(scenario, booking.Appointment)).Where(n => n.Kind == NotificationKinds.Reminder).ToList();
        reminders.Count.ShouldBe(2);

        clock.Frozen = reminders[0].DueAt.AddMinutes(1);
        await RunDueAsync(scenario);
        (await SentAsync(scenario)).Count.ShouldBe(2);

        await scenario.WithScopeAsync(async sp =>
        {
            using var _ = sp.GetRequiredService<Healthy.Shared.Application.Establishments.IEstablishmentContextAccessor>().Use(null, booking.Patient);
            var db = sp.GetRequiredService<Healthy.Notification.Infrastructure.Persistence.NotificationDbContext>();
            var preference = NotificationPreference.Create(booking.Patient);
            preference.Update(false, true);
            db.NotificationPreferences.Add(preference);
            return await db.SaveChangesAsync();
        });

        clock.Frozen = reminders[1].DueAt.AddMinutes(1);
        await RunDueAsync(scenario);
        (await SentAsync(scenario)).Count.ShouldBe(2);
        (await ScheduledAsync(scenario, booking.Appointment)).Single(n => n.Id == reminders[1].Id).Status.ShouldBe(ScheduledStatus.Cancelled);
    }

    [Fact]
    public async Task Given_ProviderDown_When_ThreeAttemptsFail_Then_DeliveryFailedIsWrittenToTheOutboxWithoutPhone()
    {
        var clock = new ShiftedClock();
        await using var scenario = await StartAsync(clock, services =>
        {
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender, DownSmsSender>();
        });
        var booking = await BookAsync(scenario);
        await EventuallyAsync(async () => (await ScheduledAsync(scenario, booking.Appointment)).Any(n => n.Kind == NotificationKinds.Confirmation && n.Attempts == 1));

        clock.Frozen = DateTimeOffset.UtcNow.AddMinutes(2);
        await RunDueAsync(scenario);
        clock.Frozen = DateTimeOffset.UtcNow.AddMinutes(10);
        await RunDueAsync(scenario);

        var confirmation = (await ScheduledAsync(scenario, booking.Appointment)).Single(n => n.Kind == NotificationKinds.Confirmation);
        confirmation.Status.ShouldBe(ScheduledStatus.Failed);
        confirmation.Attempts.ShouldBe(3);
        var message = (await scenario.WithDbAsync(db => db.OutboxMessages.AsNoTracking().ToListAsync())).ShouldHaveSingleItem();
        message.EventTypeName.ShouldContain("NotificationDeliveryFailed");
        message.PayloadJson.ShouldContain("provider_error");
        message.PayloadJson.ShouldNotContain(Phone);
    }

    [Fact]
    public async Task Given_Account_When_Deleted_Then_NotificationsPreferencesAndPendingSendsArePurged()
    {
        var clock = new ShiftedClock();
        await using var scenario = await StartAsync(clock);
        var booking = await BookAsync(scenario);
        await EventuallyAsync(async () => (await ScheduledAsync(scenario, booking.Appointment)).Any(n => n.Kind == NotificationKinds.Confirmation && n.Status == ScheduledStatus.Sent));
        await scenario.WithScopeAsync(async sp =>
        {
            using var _ = sp.GetRequiredService<Healthy.Shared.Application.Establishments.IEstablishmentContextAccessor>().Use(null, booking.Patient);
            var db = sp.GetRequiredService<Healthy.Notification.Infrastructure.Persistence.NotificationDbContext>();
            db.NotificationPreferences.Add(NotificationPreference.Create(booking.Patient));
            return await db.SaveChangesAsync();
        });
        var deleted = new PatientAccountDeletedIntegrationEvent { PatientId = booking.Patient };

        await scenario.PublishAsync("patient.account-deleted", deleted, Guid.NewGuid().ToString());
        await scenario.PublishAsync("patient.account-deleted", deleted, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync("notification.patient.account-deleted", 2, Timeout);
        await EventuallyAsync(() => scenario.WithDbAsync(db => db.PatientContacts.AnyAsync(c => c.Id == booking.Patient && c.DeletedAt != null)));

        var (notifications, preferences) = await scenario.WithScopeAsync(async sp =>
        {
            using var _ = sp.GetRequiredService<Healthy.Shared.Application.Establishments.IEstablishmentContextAccessor>().Use(null, booking.Patient);
            var db = sp.GetRequiredService<Healthy.Notification.Infrastructure.Persistence.NotificationDbContext>();
            return (await db.AppNotifications.CountAsync(), await db.NotificationPreferences.CountAsync());
        });
        notifications.ShouldBe(0);
        preferences.ShouldBe(0);
        (await ScheduledAsync(scenario, booking.Appointment)).ShouldAllBe(n => n.Status == ScheduledStatus.Sent);
        (await SentAsync(scenario)).Count.ShouldBe(2); // confirmation puis suppression du compte
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_AccountDeletionAndCancellationInAnyOrder_When_Consumed_Then_NothingFailsNorIsDeadLettered(bool purgedFirst)
    {
        var clock = new ShiftedClock();
        await using var scenario = await StartAsync(clock);
        var booking = await BookAsync(scenario);
        await EventuallyAsync(async () => (await ScheduledAsync(scenario, booking.Appointment)).Any(n => n.Kind == NotificationKinds.Confirmation && n.Status == ScheduledStatus.Sent));
        async Task DeleteAsync()
        {
            await scenario.PublishAsync("patient.account-deleted", new PatientAccountDeletedIntegrationEvent { PatientId = booking.Patient }, Guid.NewGuid().ToString());
            await scenario.WaitForAcknowledgementAsync("notification.patient.account-deleted", 1, Timeout);
        }

        async Task CancelAsync()
        {
            await scenario.PublishAsync("appointment.cancelled.v2", new AppointmentCancelledV2IntegrationEvent
            {
                AppointmentId = booking.Appointment,
                Code = "RDV-TEST1",
                PatientId = booking.Patient,
                BookedByPatientId = booking.Patient,
                ProfessionalId = booking.Professional,
                SiteId = booking.Site,
                Start = booking.Start,
                CancelledBy = "patient"
            }, Guid.NewGuid().ToString());
            await scenario.WaitForAcknowledgementAsync("notification.appointment.cancelled.v2", 1, Timeout);
        }

        if (purgedFirst)
        {
            await DeleteAsync();
            await CancelAsync();
        }
        else
        {
            await CancelAsync();
            await DeleteAsync();
        }

        var rows = await ScheduledAsync(scenario, booking.Appointment);
        rows.ShouldAllBe(n => n.Status != ScheduledStatus.Scheduled && n.Status != ScheduledStatus.Failed);
        (await scenario.Client.GetQueueDepthAsync(NotificationScenario.DeadLetterQueue("notification.appointment.cancelled.v2"))).ShouldBe(0u);
        (await scenario.Client.GetQueueDepthAsync(NotificationScenario.DeadLetterQueue("notification.patient.account-deleted"))).ShouldBe(0u);
        // Confirmation et suppression du compte, plus l'annulation seulement si elle est reçue avant la purge.
        (await SentAsync(scenario)).Count.ShouldBe(purgedFirst ? 2 : 3);
    }

    private sealed class DownSmsSender : ISmsSender
    {
        public Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default) =>
            throw new SmsSendException(DeliveryFailureReasons.ProviderError);
    }
}
