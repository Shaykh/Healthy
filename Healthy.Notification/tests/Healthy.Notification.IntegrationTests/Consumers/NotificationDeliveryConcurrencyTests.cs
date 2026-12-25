using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Consumers;

/// <summary>
/// Envois planifiés sur la base réelle, service sous <c>healthy_app</c> (REV-16-008) : ligne supprimée ou annulée pendant le lot, bail repris par une seconde instance.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class NotificationDeliveryConcurrencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string Phone = "+2250700000009";

    private sealed class ShiftedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class HookedSmsSender : ISmsSender
    {
        private int _calls;

        public List<SmsMessage> Sent { get; } = [];

        public Func<int, Task>? OnSend { get; set; }

        public async Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
        {
            var call = ++_calls;
            if (OnSend is not null)
                await OnSend(call);
            Sent.Add(message);
        }
    }

    private Task<NotificationScenario> StartAsync(ShiftedClock clock, HookedSmsSender sender) =>
        NotificationScenario.StartAsync(postgres, rabbit, services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(sender);
        }, useApplicationRole: true);

    private static async Task<List<Guid>> PlanAsync(NotificationScenario scenario, ShiftedClock clock, int count)
    {
        var patient = Guid.NewGuid();
        var now = clock.Now.UtcDateTime;
        var items = Enumerable.Range(0, count)
            .Select(i => ScheduledNotification.Create(
                NotificationKinds.Confirmation, patient, now.AddSeconds(i - count), Guid.NewGuid(), Guid.NewGuid(), now.AddDays(3), Guid.NewGuid(), $"RDV-{i}"))
            .ToList();
        await scenario.WithDbAsync(async db =>
        {
            db.PatientContacts.Add(PatientContact.Create(patient, Phone, now.AddDays(-1)));
            db.ScheduledNotifications.AddRange(items);
            return await db.SaveChangesAsync();
        });
        return items.Select(n => n.Id).ToList();
    }

    private static Task<int> RunDueAsync(NotificationScenario scenario) =>
        scenario.WithScopeAsync(sp => sp.GetRequiredService<INotificationDelivery>().RunDueAsync());

    private static Task<List<ScheduledNotification>> ReadAsync(NotificationScenario scenario) =>
        scenario.WithDbAsync(db => db.ScheduledNotifications.AsNoTracking().OrderBy(n => n.DueAt).ToListAsync());

    [Fact]
    public async Task Given_ABatch_When_ARowIsDeletedAndAnotherCancelledDuringIt_Then_TheOthersAreSentExactlyOnce()
    {
        var clock = new ShiftedClock();
        var sender = new HookedSmsSender();
        await using var scenario = await StartAsync(clock, sender);
        var ids = await PlanAsync(scenario, clock, 4);
        sender.OnSend = async call =>
        {
            if (call != 1)
                return;
            await scenario.WithDbAsync(db => db.ScheduledNotifications.Where(n => n.Id == ids[0]).ExecuteDeleteAsync());
            await scenario.WithDbAsync(db => db.ScheduledNotifications.Where(n => n.Id == ids[2])
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.Status, ScheduledStatus.Cancelled)));
        };

        await RunDueAsync(scenario);
        clock.Now += TimeSpan.FromMinutes(30);
        await RunDueAsync(scenario);

        sender.Sent.Count.ShouldBe(3);
        var rows = await ReadAsync(scenario);
        rows.Single(n => n.Id == ids[1]).Status.ShouldBe(ScheduledStatus.Sent);
        rows.Single(n => n.Id == ids[2]).Status.ShouldBe(ScheduledStatus.Cancelled);
        rows.Single(n => n.Id == ids[3]).Status.ShouldBe(ScheduledStatus.Sent);
        (await scenario.WithDbAsync(db => db.SmsLogs.CountAsync())).ShouldBe(3);
    }

    [Fact]
    public async Task Given_ASlowProvider_When_ASecondInstanceRunsPastTheBatchLease_Then_EachSmsIsSentOnce()
    {
        var clock = new ShiftedClock();
        var sender = new HookedSmsSender();
        await using var scenario = await StartAsync(clock, sender);
        await PlanAsync(scenario, clock, 3);
        sender.OnSend = async call =>
        {
            clock.Now += TimeSpan.FromSeconds(90);
            if (call == 2)
                await RunDueAsync(scenario);
        };

        await RunDueAsync(scenario);

        sender.Sent.Count.ShouldBe(3);
        (await ReadAsync(scenario)).ShouldAllBe(n => n.Status == ScheduledStatus.Sent && n.Attempts == 1);
    }
}
