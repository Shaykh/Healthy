using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Payment;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

/// <summary>Échec de paiement, expiration de la retenue et remboursement (itération 17, D12, CT-17-011 et CT-17-022).</summary>
public sealed class PaymentNotificationTests : IDisposable
{
    private readonly Bench _bench = new();

    public void Dispose() => _bench.Dispose();

    private PaymentFailedIntegrationEvent Failed() => new()
    {
        PaymentId = Guid.NewGuid(),
        AppointmentId = _bench.Appointment,
        Code = "RDV-ABC123",
        PatientId = _bench.Dependent,
        BookedByPatientId = _bench.Guardian,
        ReasonCode = "insufficient_funds",
        OccurredOn = _bench.Clock.Now
    };

    private AppointmentExpiredIntegrationEvent Expired() => new()
    {
        AppointmentId = _bench.Appointment,
        Code = "RDV-ABC123",
        PatientId = _bench.Dependent,
        BookedByPatientId = _bench.Guardian,
        OccurredOn = _bench.Clock.Now
    };

    private PaymentRefundedIntegrationEvent Refunded(string cause = "cancellation", int amount = 15000) => new()
    {
        PaymentId = Guid.NewGuid(),
        RefundId = Guid.NewGuid(),
        AppointmentId = _bench.Appointment,
        Code = "RDV-ABC123",
        PatientId = _bench.Dependent,
        BookedByPatientId = _bench.Guardian,
        AmountXof = amount,
        Cause = cause,
        OccurredOn = _bench.Clock.Now
    };

    private Task HandleAsync(PaymentFailedIntegrationEvent @event) =>
        new PaymentFailedIntegrationEventHandler(_bench.Store, _bench.Delivery, _bench.Store).HandleAsync(@event);

    private Task HandleAsync(AppointmentExpiredIntegrationEvent @event) =>
        new AppointmentExpiredIntegrationEventHandler(_bench.Store, _bench.Delivery, _bench.Store).HandleAsync(@event);

    private Task HandleAsync(PaymentRefundedIntegrationEvent @event) =>
        new PaymentRefundedIntegrationEventHandler(_bench.Store, _bench.Delivery, _bench.Store).HandleAsync(@event);

    [Fact]
    public async Task Given_PaymentFailed_When_DeliveredTwice_Then_OneApplicationNotificationForTheBookerAndNoSms()
    {
        var failed = Failed();

        await HandleAsync(failed);
        await HandleAsync(failed);

        _bench.Sms.Sent.ShouldBeEmpty();
        var notification = _bench.Store.Applications.ShouldHaveSingleItem();
        notification.PatientId.ShouldBe(_bench.Guardian);
        notification.Kind.ShouldBe("payment_failed");
        notification.AppointmentId.ShouldBe(_bench.Appointment);
        notification.Title.ShouldNotBeNullOrWhiteSpace();
        notification.Body.ShouldContain("RDV-ABC123");
        notification.Body.ShouldNotContain("insufficient", Case.Insensitive);
    }

    [Fact]
    public async Task Given_AppointmentExpired_When_DeliveredTwice_Then_OneApplicationNotificationAndNoSms()
    {
        var expired = Expired();

        await HandleAsync(expired);
        await HandleAsync(expired);

        _bench.Sms.Sent.ShouldBeEmpty();
        var notification = _bench.Store.Applications.ShouldHaveSingleItem();
        notification.PatientId.ShouldBe(_bench.Guardian);
        notification.Kind.ShouldBe("appointment_expired");
        notification.Body.ShouldContain("RDV-ABC123");
    }

    [Fact]
    public async Task Given_ExpiredAppointment_When_ConfirmedByALatePayment_Then_ConfirmationAndRemindersAreSent()
    {
        await HandleAsync(Expired());
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);

        await _bench.BookAsync();

        _bench.Sms.Sent.ShouldHaveSingleItem().Text.ShouldContain("confirme");
        _bench.Reminders().Count.ShouldBe(2);
    }

    [Theory]
    [InlineData("cancellation", "annulation")]
    [InlineData("unapplied_payment", "n'a pas pu etre applique")]
    [InlineData("manual", "sur votre paiement")]
    public async Task Given_Refund_When_DeliveredTwice_Then_OneSmsPerCauseAndTheSameApplicationNotification(string cause, string expected)
    {
        var refunded = Refunded(cause);

        await HandleAsync(refunded);
        await HandleAsync(refunded);

        var sms = _bench.Sms.Sent.ShouldHaveSingleItem();
        sms.To.ShouldBe(Bench.GuardianPhone);
        sms.Text.ShouldContain(expected);
        sms.Text.ShouldContain("15 000 FCFA");
        sms.Text.ShouldContain("RDV-ABC123");
        sms.Text.ShouldNotContain("Awa");
        sms.Text.ShouldNotContain("Cocody");
        var notification = _bench.Store.Applications.ShouldHaveSingleItem();
        notification.PatientId.ShouldBe(_bench.Guardian);
        notification.Kind.ShouldBe("payment_refunded");
        notification.Body.ShouldBe(sms.Text);
        _bench.Store.Scheduled.ShouldHaveSingleItem().AmountXof.ShouldBeNull();
    }

    [Theory]
    [InlineData("cancellation")]
    [InlineData("unapplied_payment")]
    [InlineData("manual")]
    public void Given_LongestCodeAndAmount_When_Rendering_Then_OneAsciiSms(string cause)
    {
        var code = new string('X', 30);

        var text = SmsTemplates.PaymentRefunded(cause, code, int.MaxValue);

        text.Length.ShouldBeLessThanOrEqualTo(SmsTemplates.MaxLength);
        text.ShouldAllBe(c => c >= ' ' && c <= '~');
        text.ShouldContain("2 147 483 647 FCFA");
        text.ShouldContain(code);
    }

    [Fact]
    public async Task Given_UnknownCause_When_Handling_Then_ThePermanentFailureIsRaisedAndNothingIsSent()
    {
        await Should.ThrowAsync<Healthy.Shared.Application.Common.PermanentIntegrationEventException>(() => HandleAsync(Refunded("other")));

        _bench.Sms.Sent.ShouldBeEmpty();
        _bench.Store.Scheduled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RemindersDisabled_When_Refunded_Then_TheSmsIsStillSent()
    {
        var preference = NotificationPreference.Create(_bench.Guardian);
        preference.Update(false, false);
        _bench.Store.Preferences.Add(preference);

        await HandleAsync(Refunded());

        _bench.Sms.Sent.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Given_PurgedContact_When_PaymentEventsArrive_Then_NothingIsSentNorRetried()
    {
        _bench.Store.Contacts.Single().Purge();

        await HandleAsync(Refunded());
        await HandleAsync(Failed());
        await HandleAsync(Expired());
        await _bench.RunAtAsync(Bench.Start);

        _bench.Sms.Sent.ShouldBeEmpty();
        _bench.Store.Applications.ShouldBeEmpty();
        _bench.Store.Scheduled.ShouldAllBe(s => s.Status == ScheduledStatus.Cancelled && s.AmountXof == null);
        _bench.Store.Outbox.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PaymentData_When_TheAccountIsDeleted_Then_PendingRefundAndNotificationsArePurged()
    {
        await HandleAsync(Failed());
        _bench.Sms.Failure = new IOException("provider down");
        await HandleAsync(Refunded());
        _bench.Sms.Failure = null;
        var dispatcher = new SmsDispatcher(_bench.Sms, _bench.Store, _bench.Store, new CapturingLogger<SmsDispatcher>(_bench.Logs));
        var deletion = new PatientAccountDeletedIntegrationEventHandler(
            dispatcher, _bench.Store, _bench.Store, _bench.Store, _bench.Store, _bench.Context, _bench.Store,
            new CapturingLogger<PatientAccountDeletedIntegrationEventHandler>(_bench.Logs));

        await deletion.HandleAsync(new Healthy.Shared.IntegrationEvents.Patient.PatientAccountDeletedIntegrationEvent { PatientId = _bench.Guardian });
        await _bench.RunAtAsync(Bench.Start);

        _bench.Store.Applications.ShouldBeEmpty();
        _bench.Store.Scheduled.ShouldNotContain(s => s.Kind == NotificationKinds.RefundCancellation);
        _bench.Store.Scheduled.ShouldAllBe(s => s.AmountXof == null);
        _bench.Sms.Sent.ShouldHaveSingleItem().Text.ShouldBe(SmsTemplates.AccountDeleted());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ARefundSmsToRetry_When_TheAppointmentChanges_Then_TheRefundSmsIsStillSent(bool cancelled)
    {
        _bench.Sms.Failure = new IOException("provider down");
        await HandleAsync(Refunded("manual"));
        _bench.Sms.Failure = null;
        _bench.Clock.Now = _bench.Clock.Now.AddSeconds(1);

        if (cancelled)
            await _bench.CancelAsync();
        else
            await _bench.RescheduleAsync(_bench.Rescheduled(Bench.Start.AddDays(1)));
        await _bench.RunAtAsync(_bench.Clock.Now.AddHours(1));

        _bench.Sms.Sent.ShouldContain(m => m.Text.Contains("rembours"));
    }

    [Fact]
    public async Task Given_ARefundThatAlwaysFails_When_Abandoned_Then_NoAmountIsKept()
    {
        _bench.Sms.Failure = new IOException("provider down");
        await HandleAsync(Refunded());

        await _bench.RunAtAsync(_bench.Clock.Now.AddMinutes(2));
        await _bench.RunAtAsync(_bench.Clock.Now.AddMinutes(10));

        var scheduled = _bench.Store.Scheduled.ShouldHaveSingleItem();
        scheduled.Status.ShouldBe(ScheduledStatus.Failed);
        scheduled.AmountXof.ShouldBeNull();
    }
}
