using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Notification;
using Healthy.Shared.IntegrationEvents.Staff;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

/// <summary>Confirmation, rappels, annulation, déplacement, offre et échecs d'envoi (CT-16-009, 010, 019, 020).</summary>
public sealed class AppointmentNotificationTests : IDisposable
{
    private readonly Bench _bench = new();

    public void Dispose() => _bench.Dispose();

    private static DateTime DayBefore18 => Bench.Start.Date.AddDays(-1).AddHours(18);

    [Fact]
    public async Task Given_AppointmentOfADependent_When_Booked_Then_TheGuardianGetsTheConfirmationSms()
    {
        await _bench.BookAsync();

        var sms = _bench.Sms.Sent.ShouldHaveSingleItem();
        sms.To.ShouldBe(Bench.GuardianPhone);
        sms.Text.ShouldContain("RDV-ABC123");
        sms.Text.ShouldContain("Awa Kouassi");
        sms.Text.ShouldContain("Clinique Cocody");
        sms.Text.ShouldContain("09:30");
    }

    [Fact]
    public async Task Given_Booked_When_TheSmsIsSent_Then_AnApplicationNotificationWithTheSameContentBelongsToTheRecipient()
    {
        await _bench.BookAsync();

        var notification = _bench.Store.Applications.ShouldHaveSingleItem();
        notification.PatientId.ShouldBe(_bench.Guardian);
        notification.Kind.ShouldBe("appointment_confirmed");
        notification.Body.ShouldBe(_bench.Sms.Sent.Single().Text);
        notification.AppointmentId.ShouldBe(_bench.Appointment);
        notification.WaitlistOfferId.ShouldBeNull();
        notification.Title.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Given_Booked_When_Handling_Then_RemindersAreScheduledTheDayBeforeAndTwoHoursBefore()
    {
        await _bench.BookAsync();

        _bench.Reminders().Select(r => r.DueAt).ShouldBe([DayBefore18, Bench.Start.AddHours(-2)]);
        _bench.Reminders().ShouldAllBe(r => r.RecipientPatientId == _bench.Guardian);
    }

    [Fact]
    public async Task Given_Booked_When_DeliveredTwice_Then_OneSmsAndOneSetOfReminders()
    {
        var booked = _bench.Booked();
        await _bench.BookAsync(booked);
        await _bench.BookAsync(booked);

        _bench.Sms.Sent.ShouldHaveSingleItem();
        _bench.Store.Applications.ShouldHaveSingleItem();
        _bench.Reminders().Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ThursdayMorningAppointment_When_WednesdayAt18_Then_ReminderSmsIsSent()
    {
        await _bench.BookAsync();

        await _bench.RunAtAsync(DayBefore18.AddMinutes(-1));
        _bench.Sms.Sent.Count.ShouldBe(1);
        await _bench.RunAtAsync(DayBefore18);

        _bench.Sms.Sent.Count.ShouldBe(2);
        _bench.Sms.Sent[1].Text.ShouldContain("rappel", Case.Insensitive);
        _bench.Store.Applications.Select(a => a.Kind).ShouldBe(["appointment_confirmed", "appointment_reminder"]);

        await _bench.RunAtAsync(Bench.Start.AddHours(-2));
        _bench.Sms.Sent.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Given_TheServiceWasDownPastTheAppointment_When_TheTaskRuns_Then_NoPastReminderIsSent()
    {
        await _bench.BookAsync();

        await _bench.RunAtAsync(Bench.Start.AddMinutes(1));

        _bench.Sms.Sent.Count.ShouldBe(1);
        _bench.Reminders(ScheduledStatus.Cancelled).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_RemindersDisabled_When_Due_Then_NoReminderButTheConfirmationAndCancellationAreSent()
    {
        var preference = NotificationPreference.Create(_bench.Guardian);
        await _bench.BookAsync();
        preference.Update(false, true);
        _bench.Store.Preferences.Add(preference);

        await _bench.RunAtAsync(DayBefore18);
        _bench.Sms.Sent.Count.ShouldBe(1);

        await _bench.CancelAsync();
        _bench.Sms.Sent.Count.ShouldBe(2);
        _bench.Store.Applications.Select(a => a.Kind).ShouldBe(["appointment_confirmed", "appointment_cancelled"]);
    }

    [Fact]
    public async Task Given_Cancelled_When_TheReminderTimeArrives_Then_NothingIsSent()
    {
        await _bench.BookAsync();
        await _bench.CancelAsync();

        await _bench.RunAtAsync(DayBefore18);
        await _bench.RunAtAsync(Bench.Start.AddHours(-2));

        _bench.Sms.Sent.Count.ShouldBe(2);
        _bench.Sms.Sent[1].Text.ShouldContain("annule");
        _bench.Reminders().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_CancellationReceivedBeforeTheBooking_When_TheBookingArrives_Then_NoConfirmationNorReminder()
    {
        var booked = _bench.Booked();
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await _bench.CancelAsync();

        await _bench.BookAsync(booked);

        _bench.Sms.Sent.ShouldHaveSingleItem().Text.ShouldContain("annule");
        _bench.Reminders().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Rescheduled_When_Handling_Then_RemindersMoveAndTheSmsCarriesTheNewTime()
    {
        await _bench.BookAsync();
        var newStart = Bench.Start.AddDays(3).AddHours(5);
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);

        await _bench.RescheduleAsync(_bench.Rescheduled(newStart));

        _bench.Sms.Sent[1].Text.ShouldContain("10/01");
        _bench.Sms.Sent[1].Text.ShouldContain("14:30");
        _bench.Reminders().Select(r => r.DueAt).ShouldBe([newStart.Date.AddDays(-1).AddHours(18), newStart.AddHours(-2)]);
        await _bench.RunAtAsync(DayBefore18);
        _bench.Sms.Sent.Count.ShouldBe(2);
        _bench.Store.Applications[1].Kind.ShouldBe("appointment_rescheduled");
    }

    [Fact]
    public async Task Given_ReschedulingBackToTheFirstSlot_When_Handling_Then_TheFirstRemindersAreRevived()
    {
        await _bench.BookAsync();
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await _bench.RescheduleAsync(_bench.Rescheduled(Bench.Start.AddDays(3)));
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await _bench.RescheduleAsync(_bench.Rescheduled(Bench.Start));

        _bench.Reminders().Select(r => r.DueAt).ShouldBe([DayBefore18, Bench.Start.AddHours(-2)]);
        _bench.Store.Scheduled.GroupBy(s => (s.AppointmentId, s.Kind, s.DueAt)).ShouldAllBe(g => g.Count() == 1);
    }

    [Fact]
    public async Task Given_SettingsChangedAfterBooking_When_Rescheduling_Then_TheBookingTimeVersionStillApplies()
    {
        var first = new EstablishmentReminderSettingsChangedIntegrationEventHandler(_bench.Store, _bench.Context, _bench.Store);
        await first.HandleAsync(Settings(1, _bench.Clock.Now.AddDays(-1), "PT3H"));
        await _bench.BookAsync();
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await first.HandleAsync(Settings(2, _bench.Clock.Now, "PT1H"));

        _bench.Reminders().Select(r => r.DueAt).ShouldBe([Bench.Start.AddHours(-3)]);
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        var newStart = Bench.Start.AddDays(1);
        await _bench.RescheduleAsync(_bench.Rescheduled(newStart));

        _bench.Reminders().Select(r => r.DueAt).ShouldBe([newStart.AddHours(-3)]);
    }

    [Fact]
    public async Task Given_SettingsPublishedAfterTheBooking_When_Consumed_Late_Then_TheVersionInForceAtBookingApplies()
    {
        var handler = new EstablishmentReminderSettingsChangedIntegrationEventHandler(_bench.Store, _bench.Context, _bench.Store);
        var booked = _bench.Booked();
        await handler.HandleAsync(Settings(1, booked.OccurredOn.AddDays(-1), "PT4H"));
        await handler.HandleAsync(Settings(2, booked.OccurredOn.AddSeconds(30), "PT1H"));
        await handler.HandleAsync(Settings(1, booked.OccurredOn.AddDays(-1), "PT4H"));

        await _bench.BookAsync(booked);

        _bench.Store.Settings.Count.ShouldBe(2);
        _bench.Reminders().Select(r => r.DueAt).ShouldBe([Bench.Start.AddHours(-4)]);
    }

    private EstablishmentSettingsChangedIntegrationEvent Settings(int version, DateTime effectiveFrom, params string[] reminders) => new()
    {
        EstablishmentId = _bench.Establishment,
        Version = version,
        EffectiveFrom = effectiveFrom,
        Settings = new EstablishmentSettingsPayload { Reminders = reminders }
    };

    [Fact]
    public async Task Given_SlotReleased_When_Handling_Then_TheRecipientGetsTheOfferLink()
    {
        var offerId = Guid.NewGuid();
        var released = new SlotReleasedIntegrationEvent
        {
            SlotId = Guid.NewGuid(),
            ProfessionalId = _bench.Professional,
            SiteId = _bench.Site,
            ActId = Guid.NewGuid(),
            Start = Bench.Start,
            OfferId = offerId,
            WaitlistPatientId = _bench.Dependent,
            RecipientPatientId = _bench.Guardian,
            ExpiresAt = _bench.Clock.Now.AddMinutes(30),
            OccurredOn = _bench.Clock.Now
        };
        var handler = new SlotReleasedIntegrationEventHandler(_bench.Store, _bench.Delivery, _bench.Store);

        await handler.HandleAsync(released);
        await handler.HandleAsync(released);

        var sms = _bench.Sms.Sent.ShouldHaveSingleItem();
        sms.To.ShouldBe(Bench.GuardianPhone);
        sms.Text.ShouldContain($"https://patient.test/rendez-vous/offre/{offerId}");
        var notification = _bench.Store.Applications.ShouldHaveSingleItem();
        notification.Kind.ShouldBe("waitlist_offer");
        notification.WaitlistOfferId.ShouldBe(offerId);
        notification.AppointmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ExpiredOffer_When_Retrying_Then_NotSent()
    {
        _bench.Sms.Failure = new TimeoutException();
        var handler = new SlotReleasedIntegrationEventHandler(_bench.Store, _bench.Delivery, _bench.Store);
        await handler.HandleAsync(new SlotReleasedIntegrationEvent
        {
            OfferId = Guid.NewGuid(),
            RecipientPatientId = _bench.Guardian,
            ProfessionalId = _bench.Professional,
            SiteId = _bench.Site,
            Start = Bench.Start,
            ExpiresAt = _bench.Clock.Now.AddMinutes(30),
            OccurredOn = _bench.Clock.Now
        });
        _bench.Sms.Failure = null;

        await _bench.RunAtAsync(_bench.Clock.Now.AddMinutes(31));

        _bench.Sms.Sent.ShouldBeEmpty();
        _bench.Store.Scheduled.Single().Status.ShouldBe(ScheduledStatus.Cancelled);
    }

    [Theory]
    [InlineData("timeout", "timeout")]
    [InlineData("recipient", "invalid_recipient")]
    [InlineData("provider", "provider_error")]
    [InlineData("other", "unknown")]
    public async Task Given_ProviderFailure_When_ThreeSpacedAttempts_Then_DeliveryFailedWithAClosedCodeAndAMetric(string failure, string reason)
    {
        _bench.Sms.Failure = failure switch
        {
            "timeout" => new TimeoutException($"timeout for {Bench.GuardianPhone}"),
            "recipient" => new Healthy.Notification.Application.Sms.SmsSendException(DeliveryFailureReasons.InvalidRecipient),
            "provider" => new Healthy.Notification.Application.Sms.SmsSendException(DeliveryFailureReasons.ProviderError),
            _ => new ArithmeticException("boom")
        };
        var start = _bench.Clock.Now;

        await _bench.BookAsync();
        _bench.Sms.Calls.ShouldBe(1);
        await _bench.RunAtAsync(start.AddSeconds(30));
        _bench.Sms.Calls.ShouldBe(1);
        await _bench.RunAtAsync(start.AddMinutes(1));
        _bench.Sms.Calls.ShouldBe(2);
        _bench.Store.Outbox.ShouldBeEmpty();
        await _bench.RunAtAsync(start.AddMinutes(6));
        _bench.Sms.Calls.ShouldBe(3);
        await _bench.RunAtAsync(start.AddMinutes(30));
        _bench.Sms.Calls.ShouldBe(3);

        var (routingKey, published) = _bench.Store.Outbox.ShouldHaveSingleItem();
        routingKey.ShouldBe("notification.delivery-failed");
        var failed = published.ShouldBeOfType<NotificationDeliveryFailedIntegrationEvent>();
        failed.ReasonCode.ShouldBe(reason);
        failed.Channel.ShouldBe("sms");
        failed.NotificationId.ShouldBe(_bench.Store.Scheduled.Single(s => s.Kind == NotificationKinds.Confirmation).Id);
        var measure = _bench.Measures.ShouldHaveSingleItem();
        measure.Value.ShouldBe(1);
        measure.Tags["reason"].ShouldBe(reason);
        _bench.Store.Applications.ShouldBeEmpty();
        _bench.Logs.ShouldAllBe(line => !line.Contains(Bench.GuardianPhone));
    }

    [Fact]
    public async Task Given_ContactNotYetProjected_When_Booked_Then_RetriedAndSentOnceTheContactArrives()
    {
        var contact = _bench.Store.Contacts.Single();
        _bench.Store.Contacts.Clear();
        var start = _bench.Clock.Now;

        await _bench.BookAsync();
        _bench.Sms.Sent.ShouldBeEmpty();
        _bench.Store.Contacts.Add(contact);
        await _bench.RunAtAsync(start.AddMinutes(1));

        _bench.Sms.Sent.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Given_PurgedContact_When_Due_Then_Cancelled()
    {
        _bench.Store.Contacts.Single().Purge();

        await _bench.BookAsync();

        _bench.Sms.Calls.ShouldBe(0);
        _bench.Store.Scheduled.Single(s => s.Kind == NotificationKinds.Confirmation).Status.ShouldBe(ScheduledStatus.Cancelled);
    }

    [Fact]
    public async Task Given_UnknownNames_When_Booked_Then_SmsStillSent()
    {
        _bench.Store.Names.Clear();

        await _bench.BookAsync();

        _bench.Sms.Sent.ShouldHaveSingleItem().Text.ShouldContain("RDV-ABC123");
    }

    /// <summary>Données de santé : ni acte, ni spécialité, ni motif dans les SMS, les notifications et les journaux (les événements n'en portent pas, les noms projetés viennent des fiches publiques).</summary>
    [Fact]
    public async Task Given_HealthDataEverywhereItCouldLeak_When_TheWholeLifecycleRuns_Then_NoneReachesSmsNotificationsNorLogs()
    {
        const string bio = "Cardiologie interventionnelle, suivi du VIH";
        var profile = new ProfessionalNameChangedIntegrationEventHandler(_bench.Store, _bench.Store);
        await profile.HandleAsync(new ProfessionalProfileChangedIntegrationEvent
        {
            ProfessionalId = _bench.Professional,
            DisplayName = "Dr Awa Kouassi",
            Profession = "medecin",
            SpecialtyCodes = ["cardiologie"],
            Bio = bio,
            OccurredOn = _bench.Clock.Now
        });
        var booked = _bench.Booked();
        var act = booked.ActId.ToString();
        await _bench.BookAsync(booked);
        await _bench.RunAtAsync(DayBefore18);
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await _bench.RescheduleAsync(_bench.Rescheduled(Bench.Start.AddDays(1)));
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await _bench.CancelAsync();

        var everything = _bench.Sms.Sent.Select(s => s.Text)
            .Concat(_bench.Store.Applications.SelectMany(a => new[] { a.Title, a.Body }))
            .Concat(_bench.Logs)
            .ToList();
        everything.Count.ShouldBeGreaterThan(6);
        foreach (var forbidden in new[] { "cardiolog", "VIH", "medecin", act, "motif", Bench.GuardianPhone })
            everything.ShouldAllBe(line => !line.Contains(forbidden, StringComparison.OrdinalIgnoreCase), forbidden);
        typeof(AppointmentCancelledV2IntegrationEvent).GetProperty("Reason").ShouldBeNull();
    }

    [Fact]
    public async Task Given_SiteAndProfessionalEvents_When_DeliveredOutOfOrder_Then_TheLatestNameWins()
    {
        var sites = new SiteNameChangedIntegrationEventHandler(_bench.Store, _bench.Store);
        var siteId = Guid.NewGuid();
        await sites.HandleAsync(new SiteChangedIntegrationEvent { SiteId = siteId, Name = "Nouveau", OccurredOn = _bench.Clock.Now });
        await sites.HandleAsync(new SiteChangedIntegrationEvent { SiteId = siteId, Name = "Ancien", OccurredOn = _bench.Clock.Now.AddDays(-1) });

        _bench.Store.Names.Single(n => n.Id == siteId).Name.ShouldBe("Nouveau");
    }
}
