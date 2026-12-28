using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Domain.Tests;

/// <summary>Échéances des rappels et cycle de vie d'un envoi planifié (CT-16-009, 010).</summary>
public sealed class SchedulingTests
{
    private static readonly TimeZoneInfo Abidjan = TimeZoneInfo.FindSystemTimeZoneById("Africa/Abidjan");

    // Jeudi 7 janvier 2027, 9 h 30 à Abidjan (UTC).
    private static readonly DateTime Start = new(2027, 1, 7, 9, 30, 0, DateTimeKind.Utc);

    private static readonly TimeSpan[] Delays = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    private static ScheduledNotification NewScheduled(DateTime due) =>
        ScheduledNotification.Create(NotificationKinds.Reminder, Guid.NewGuid(), due, Guid.NewGuid(), Guid.NewGuid(), Start, Guid.NewGuid(), "RDV-ABC123");

    [Theory]
    [InlineData("D-1@18:00", "2027-01-06T18:00:00Z")]
    [InlineData("D-1@07:05", "2027-01-06T07:05:00Z")]
    [InlineData("PT2H", "2027-01-07T07:30:00Z")]
    [InlineData("PT30M", "2027-01-07T09:00:00Z")]
    [InlineData("PT999H", "2026-11-26T18:30:00Z")]
    public void Given_Offset_When_Computing_Then_DueAtFollowsIt(string offset, string expected) =>
        ReminderSchedule.DueAt(offset, Start, Abidjan).ShouldBe(DateTime.Parse(expected).ToUniversalTime());

    [Theory]
    [InlineData("")]
    [InlineData("D-2@18:00")]
    [InlineData("PT0H")]
    [InlineData("D-1@25:00")]
    [InlineData("2H")]
    public void Given_UnknownOffset_When_Computing_Then_Null(string offset) =>
        ReminderSchedule.DueAt(offset, Start, Abidjan).ShouldBeNull();

    [Fact]
    public void Given_DefaultOffsets_When_BookedLongBefore_Then_TwoDueTimes() =>
        ReminderSchedule.UpcomingDueTimes(ReminderSchedule.Default, Start, Start.AddDays(-5), Abidjan)
            .ShouldBe([Start.Date.AddDays(-1).AddHours(18), Start.AddHours(-2)]);

    [Fact]
    public void Given_BookedOneHourBefore_When_ListingDueTimes_Then_PastRemindersAreSkipped() =>
        ReminderSchedule.UpcomingDueTimes(ReminderSchedule.Default, Start, Start.AddHours(-1), Abidjan).ShouldBeEmpty();

    [Fact]
    public void Given_TwoOffsetsWithTheSameDueTime_When_Listing_Then_OneOnly() =>
        ReminderSchedule.UpcomingDueTimes(["PT2H", "PT120M"], Start, Start.AddDays(-1), Abidjan).ShouldHaveSingleItem();

    [Fact]
    public void Given_Scheduled_When_ThreeFailures_Then_FailedAfterSpacedRetries()
    {
        var now = Start.AddDays(-2);
        var notification = NewScheduled(now);

        notification.RecordFailure(now, Delays).ShouldBeFalse();
        notification.NextAttemptAt.ShouldBe(now.AddMinutes(1));
        notification.RecordFailure(now.AddMinutes(1), Delays).ShouldBeFalse();
        notification.NextAttemptAt.ShouldBe(now.AddMinutes(6));
        notification.RecordFailure(now.AddMinutes(6), Delays).ShouldBeTrue();

        notification.Attempts.ShouldBe(3);
        notification.Status.ShouldBe(ScheduledStatus.Failed);
    }

    [Fact]
    public void Given_Sent_When_Cancelling_Then_StaysSent()
    {
        var notification = NewScheduled(Start.AddDays(-1));
        notification.MarkSent(Start.AddDays(-1));

        notification.Cancel();

        notification.Status.ShouldBe(ScheduledStatus.Sent);
        notification.Attempts.ShouldBe(1);
        notification.SentAt.ShouldNotBeNull();
    }

    [Fact]
    public void Given_CancelledEnvoi_When_Reviving_Then_Scheduled()
    {
        var notification = NewScheduled(Start.AddDays(-1));
        notification.Cancel();

        notification.Revive(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start);

        notification.Status.ShouldBe(ScheduledStatus.Scheduled);
        notification.NextAttemptAt.ShouldBe(notification.DueAt);
    }

    [Fact]
    public void Given_Schedule_When_OlderRescheduleArrives_Then_Ignored()
    {
        var schedule = AppointmentSchedule.Create(Guid.NewGuid(), Start, Start.AddDays(-3));

        schedule.Reschedule(Start.AddDays(1), Start.AddDays(-4)).ShouldBeFalse();
        schedule.Reschedule(Start.AddDays(1), Start.AddDays(-2)).ShouldBeTrue();
        schedule.Start.ShouldBe(Start.AddDays(1));
    }

    [Fact]
    public void Given_CancelledSchedule_When_Rescheduling_Then_Ignored()
    {
        var schedule = AppointmentSchedule.Create(Guid.NewGuid(), Start, Start.AddDays(-3));
        schedule.Cancel(Start.AddDays(-2));

        schedule.Reschedule(Start.AddDays(1), Start.AddDays(-1)).ShouldBeFalse();
        schedule.Cancelled.ShouldBeTrue();
    }

    [Fact]
    public void Given_Notification_When_MarkedReadTwice_Then_FirstDateKept()
    {
        var notification = AppNotification.Create(Guid.NewGuid(), Guid.NewGuid(), "appointment_confirmed", "Titre", "Corps", Start, Guid.NewGuid(), null);

        notification.MarkRead(Start);
        notification.MarkRead(Start.AddHours(1));

        notification.ReadAt.ShouldBe(Start);
    }

    [Fact]
    public void Given_NewPreferences_When_Updating_Then_ChoicesKept()
    {
        var preference = NotificationPreference.Create(Guid.NewGuid());
        preference.Reminders.ShouldBeTrue();
        preference.Email.ShouldBeTrue();

        preference.Update(false, false);

        preference.Reminders.ShouldBeFalse();
        preference.Email.ShouldBeFalse();
    }

    [Fact]
    public void Given_Name_When_OlderEventArrives_Then_Ignored()
    {
        var projection = DisplayNameProjection.Create(Guid.NewGuid(), DisplayNameProjection.Site, "Site A", Start);

        projection.Apply("Ancien", Start.AddDays(-1)).ShouldBeFalse();
        projection.Apply("Nouveau", Start.AddDays(1)).ShouldBeTrue();
        projection.Name.ShouldBe("Nouveau");
    }
}
