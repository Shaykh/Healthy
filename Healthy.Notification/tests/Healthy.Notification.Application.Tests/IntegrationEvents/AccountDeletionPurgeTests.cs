using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.IntegrationEvents;

/// <summary>Purge à la suppression du compte (décision du point d'arrêt 3) : notifications, préférences et envois en attente du patient, y compris comme responsable.</summary>
public sealed class AccountDeletionPurgeTests
{
    [Fact]
    public async Task Given_PatientData_When_AccountDeletedIsConsumedTwice_Then_OnlyHisDataIsPurged()
    {
        using var bench = new Bench();
        var (store, guardian, other) = (bench.Store, bench.Guardian, Guid.NewGuid());
        store.Contacts.Add(PatientContact.Create(guardian, Bench.GuardianPhone, DateTime.UtcNow.AddDays(-1)));
        ScheduledNotification Planned(Guid recipient) => ScheduledNotification.Create(
            NotificationKinds.Reminder, recipient, Bench.Start.AddHours(-2), bench.Professional, bench.Site, Bench.Start, Guid.NewGuid(), "RDV-1");
        var sent = Planned(guardian);
        sent.MarkSent(Bench.Start.AddDays(-2));
        var foreign = Planned(other);
        store.Scheduled.AddRange([Planned(guardian), sent, foreign]);
        foreach (var patient in new[] { guardian, other })
        {
            store.Applications.Add(AppNotification.Create(patient, Guid.NewGuid(), "appointment_reminder", "T", "B", Bench.Start, Guid.NewGuid(), null));
            store.Preferences.Add(NotificationPreference.Create(patient));
        }

        var dispatcher = new Mock<ISmsDispatcher>();
        var handler = new PatientAccountDeletedIntegrationEventHandler(
            dispatcher.Object, store, store, store, store, bench.Context, store, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);
        var deleted = new PatientAccountDeletedIntegrationEvent { PatientId = guardian };

        await handler.HandleAsync(deleted);
        dispatcher.Setup(d => d.WasSentAsync(deleted.EventId, SmsTemplateCodes.AccountDeleted, guardian.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await handler.HandleAsync(deleted);

        store.Applications.ShouldAllBe(n => n.PatientId == other);
        store.Applications.Count.ShouldBe(1);
        store.Preferences.ShouldHaveSingleItem().PatientId.ShouldBe(other);
        store.Scheduled.ShouldBe([sent, foreign], ignoreOrder: true);
        dispatcher.Verify(d => d.SendOnceAsync(deleted.EventId, SmsTemplateCodes.AccountDeleted, guardian.ToString(), guardian, Bench.GuardianPhone, SmsTemplates.AccountDeleted(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ACancellationAndAnAccountDeletion_When_ConsumedInAnyOrder_Then_NoErrorAndNothingPending(bool purgedFirst)
    {
        using var bench = new Bench();
        var store = bench.Store;
        await bench.BookAsync();
        var dispatcher = new SmsDispatcher(bench.Sms, store, store, NullLogger<SmsDispatcher>.Instance);
        var handler = new PatientAccountDeletedIntegrationEventHandler(
            dispatcher, store, store, store, store, bench.Context, store, NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);
        Task DeleteAsync() => handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = bench.Guardian });

        if (purgedFirst)
        {
            await DeleteAsync();
            await bench.CancelAsync();
        }
        else
        {
            await bench.CancelAsync();
            await DeleteAsync();
        }

        store.Scheduled.ShouldAllBe(n => n.Status == ScheduledStatus.Sent || n.Status == ScheduledStatus.Cancelled);
        bench.Sms.Sent.Count.ShouldBe(purgedFirst ? 2 : 3);
        store.Outbox.ShouldBeEmpty();
    }
}
