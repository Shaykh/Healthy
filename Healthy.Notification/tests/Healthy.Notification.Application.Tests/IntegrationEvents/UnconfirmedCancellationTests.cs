using Healthy.Notification.Domain.Scheduling;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

/// <summary>Annulation d'un rendez-vous jamais confirmé (<c>WasConfirmed</c> faux, itération 17, Q4) : sans SMS seulement si le patient annule.</summary>
public sealed class UnconfirmedCancellationTests : IDisposable
{
    private readonly Bench _bench = new();

    public void Dispose() => _bench.Dispose();

    [Fact]
    public async Task Given_NeverConfirmedAppointment_When_ThePatientCancelsTwice_Then_OneApplicationNotificationAndNoSms()
    {
        var cancelled = _bench.Cancelled() with { WasConfirmed = false };

        await _bench.CancelAsync(cancelled);
        await _bench.CancelAsync(cancelled);
        await _bench.RunAtAsync(Bench.Start);

        _bench.Sms.Sent.ShouldBeEmpty();
        var notification = _bench.Store.Applications.ShouldHaveSingleItem();
        notification.PatientId.ShouldBe(_bench.Guardian);
        notification.Kind.ShouldBe("appointment_cancelled");
        notification.Body.ShouldContain("RDV-ABC123");
        notification.Body.ShouldContain("annule");
        _bench.Reminders().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, "establishment")]
    [InlineData(true, "patient")]
    [InlineData(true, "establishment")]
    public async Task Given_OtherCancellations_When_Handling_Then_SmsAndApplicationNotification(bool wasConfirmed, string cancelledBy)
    {
        await _bench.CancelAsync(_bench.Cancelled() with { WasConfirmed = wasConfirmed, CancelledBy = cancelledBy });

        _bench.Sms.Sent.ShouldHaveSingleItem().Text.ShouldContain("annule");
        _bench.Store.Applications.ShouldHaveSingleItem().Kind.ShouldBe("appointment_cancelled");
    }

    [Fact]
    public async Task Given_NeverConfirmedCancellation_When_ABookingArrivesLate_Then_NoConfirmationNorReminder()
    {
        var booked = _bench.Booked();
        _bench.Clock.Now = _bench.Clock.Now.AddMinutes(1);
        await _bench.CancelAsync(_bench.Cancelled() with { WasConfirmed = false });

        await _bench.BookAsync(booked);

        _bench.Sms.Sent.ShouldBeEmpty();
        _bench.Reminders().ShouldBeEmpty();
        _bench.Store.Scheduled.ShouldNotContain(s => s.Kind == NotificationKinds.Confirmation);
    }
}
