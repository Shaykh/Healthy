using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.Appointments;

/// <summary>Envois planifiés face à la concurrence et aux échecs (REV-16-008) : statut et bail relus avant chaque envoi, envoi borné, pas de doublon.</summary>
public sealed class NotificationDeliveryConcurrencyTests
{
    private static List<ScheduledNotification> Due(Bench bench, int count)
    {
        var items = Enumerable.Range(0, count)
            .Select(i => ScheduledNotification.Create(
                NotificationKinds.Confirmation, bench.Guardian, bench.Clock.Now.AddSeconds(i - count), bench.Professional, bench.Site, Bench.Start, Guid.NewGuid(), $"RDV-{i}"))
            .ToList();
        bench.Store.Scheduled.AddRange(items);
        return items;
    }

    [Fact]
    public async Task Given_ABatch_When_TheSecondSendIsCancelledDuringTheFirst_Then_ItIsNotSent()
    {
        using var bench = new Bench();
        var items = Due(bench, 2);
        bench.Sms.OnSend = _ =>
        {
            items[1].Cancel();
            return Task.CompletedTask;
        };

        await bench.Delivery.RunDueAsync();

        bench.Sms.Sent.Count.ShouldBe(1);
        items[1].Status.ShouldBe(ScheduledStatus.Cancelled);
        bench.Store.Applications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ABatch_When_AnotherInstanceTookTheLeaseOfTheSecond_Then_ThisInstanceLeavesIt()
    {
        using var bench = new Bench();
        var items = Due(bench, 2);
        var otherLease = bench.Clock.Now.AddMinutes(10);
        bench.Sms.OnSend = _ =>
        {
            items[1].Lease(otherLease);
            return Task.CompletedTask;
        };

        await bench.Delivery.RunDueAsync();

        bench.Sms.Sent.Count.ShouldBe(1);
        items[1].Status.ShouldBe(ScheduledStatus.Scheduled);
        items[1].NextAttemptAt.ShouldBe(otherLease);
        items[1].Attempts.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ASlowProvider_When_ASecondPassRunsPastTheBatchLease_Then_EachSmsIsSentOnce()
    {
        using var bench = new Bench();
        Due(bench, 3);
        var calls = 0;
        bench.Sms.OnSend = async _ =>
        {
            bench.Clock.Now += bench.Options.Lease * 0.75;
            if (++calls == 2)
                await bench.Delivery.RunDueAsync(); // seconde instance, après l'échéance du bail du lot
        };

        await bench.Delivery.RunDueAsync();

        bench.Sms.Sent.Count.ShouldBe(3);
        bench.Store.Scheduled.ShouldAllBe(n => n.Status == ScheduledStatus.Sent);
        bench.Store.Applications.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Given_AProviderThatNeverAnswers_When_Sending_Then_ItIsAbortedBeforeTheLeaseExpires()
    {
        using var bench = new Bench();
        bench.Options.Lease = TimeSpan.FromMilliseconds(400);
        var item = Due(bench, 1)[0];
        bench.Sms.OnSend = token => Task.Delay(Timeout.InfiniteTimeSpan, token);

        await bench.Delivery.RunDueAsync().WaitAsync(TimeSpan.FromSeconds(5));

        item.Attempts.ShouldBe(1);
        item.Status.ShouldBe(ScheduledStatus.Scheduled);
    }

    [Fact]
    public async Task Given_TheLogWriteFailsOnceAfterTheSend_When_Delivering_Then_TheSendIsRecordedAndNotCountedAsAFailure()
    {
        using var bench = new Bench();
        var item = Due(bench, 1)[0];
        bench.Sms.OnSend = _ =>
        {
            bench.Store.SaveFailures = 1;
            return Task.CompletedTask;
        };

        await bench.Delivery.RunDueAsync();

        bench.Sms.Sent.Count.ShouldBe(1);
        item.Status.ShouldBe(ScheduledStatus.Sent);
        item.Attempts.ShouldBe(1);
    }
}
