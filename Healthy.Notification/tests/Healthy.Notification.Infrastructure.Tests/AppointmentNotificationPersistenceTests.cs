using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.Infrastructure.Migrations;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests;

/// <summary>Modèle, migration <c>AddAppointmentNotifications</c> et dépôts des notifications de rendez-vous.</summary>
public sealed class AppointmentNotificationPersistenceTests
{
    private static readonly DateTime Now = new(2027, 1, 7, 9, 0, 0, DateTimeKind.Utc);

    private static NotificationDbContext CreateContext(EstablishmentContext? context = null) =>
        context is null
            ? new(new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options)
            : new(new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, context);

    private static string MigrationSql() =>
        string.Join('\n', new AddAppointmentNotifications().UpOperations.OfType<SqlOperation>().Select(o => o.Sql));

    [Theory]
    [InlineData("AppNotifications")]
    [InlineData("NotificationPreferences")]
    public void Given_Migration_When_ReadingPatientTables_Then_RlsByPatientIsForced(string table)
    {
        var sql = MigrationSql();

        sql.ShouldContain($"ALTER TABLE \"{table}\" FORCE ROW LEVEL SECURITY");
        sql.ShouldContain($"CREATE POLICY patient_isolation ON \"{table}\"");
    }

    [Fact]
    public void Given_Migration_When_ReadingEstablishmentTables_Then_RlsByEstablishmentIsForced() =>
        MigrationSql().ShouldContain("ALTER TABLE \"ReminderSettings\" FORCE ROW LEVEL SECURITY");

    [Fact]
    public void Given_Migration_When_ReadingTheOutbox_Then_ItIsCreated() =>
        new AddAppointmentNotifications().UpOperations.OfType<CreateTableOperation>().Select(o => o.Name).ShouldContain("OutboxMessages");

    [Fact]
    public void Given_Model_When_Built_Then_TheSystemTablesAreNotScopedAndThePatientOnesAre()
    {
        using var context = CreateContext();

        context.Model.FindEntityType(typeof(AppNotification))!.GetDeclaredQueryFilters().ShouldNotBeEmpty();
        context.Model.FindEntityType(typeof(NotificationPreference))!.GetDeclaredQueryFilters().ShouldNotBeEmpty();
        context.Model.FindEntityType(typeof(ReminderSettings))!.GetDeclaredQueryFilters().ShouldNotBeEmpty();
        context.Model.FindEntityType(typeof(ScheduledNotification))!.GetDeclaredQueryFilters().ShouldBeEmpty();
    }

    [Fact]
    public void Given_Model_When_Built_Then_IdempotencyKeysAreUnique()
    {
        using var context = CreateContext();

        var scheduled = context.Model.FindEntityType(typeof(ScheduledNotification))!.GetIndexes().Where(i => i.IsUnique)
            .Select(i => string.Join(',', i.Properties.Select(p => p.Name))).ToList();
        scheduled.ShouldContain("AppointmentId,Kind,DueAt");
        scheduled.ShouldContain("WaitlistOfferId");
        context.Model.FindEntityType(typeof(AppNotification))!.GetIndexes()
            .ShouldContain(i => i.IsUnique && i.Properties.Single().Name == "ScheduledNotificationId");
        context.Model.FindEntityType(typeof(ReminderSettings))!.GetIndexes()
            .ShouldContain(i => i.IsUnique && i.Properties.Count == 2);
    }

    [Fact]
    public async Task Given_PatientNotifications_When_Listing_Then_OnlyHisOwnNewestFirst()
    {
        var accessor = new EstablishmentContext();
        await using var context = CreateContext(accessor);
        var repository = new AppNotificationRepository(context);
        var me = Guid.NewGuid();
        var old = AppNotification.Create(me, Guid.NewGuid(), "appointment_confirmed", "T", "B", Now.AddHours(-1), Guid.NewGuid(), null);
        var recent = AppNotification.Create(me, Guid.NewGuid(), "appointment_reminder", "T", "B", Now, Guid.NewGuid(), null);
        var other = AppNotification.Create(Guid.NewGuid(), Guid.NewGuid(), "appointment_reminder", "T", "B", Now, Guid.NewGuid(), null);
        await repository.AddAsync(old);
        await repository.AddAsync(recent);
        await repository.AddAsync(other);
        await context.SaveChangesAsync();

        using (accessor.Use(null, me))
        {
            var (items, total) = await repository.ListAsync(me, 1, 1);
            total.ShouldBe(2);
            items.ShouldHaveSingleItem().Id.ShouldBe(recent.Id);
            (await repository.CountUnreadAsync(me)).ShouldBe(2);
            recent.MarkRead(Now);
            await context.SaveChangesAsync();
            (await repository.CountUnreadAsync(me)).ShouldBe(1);
            (await repository.GetAsync(recent.Id, me)).ShouldNotBeNull();
            (await repository.GetAsync(other.Id, me)).ShouldBeNull();
            (await repository.ExistsAsync(old.ScheduledNotificationId)).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Given_SettingsVersions_When_ReadingTheOneInForce_Then_TheLatestEffectiveOne()
    {
        var accessor = new EstablishmentContext();
        await using var context = CreateContext(accessor);
        var repository = new ReminderSettingsRepository(context);
        var establishment = Guid.NewGuid();
        using (accessor.Use(establishment))
        {
            await repository.AddAsync(ReminderSettings.Create(establishment, 1, ["PT1H"], Now.AddDays(-2)));
            await repository.AddAsync(ReminderSettings.Create(establishment, 2, ["PT2H"], Now.AddDays(1)));
            await context.SaveChangesAsync();

            (await repository.GetInForceAsync(establishment, Now))!.Version.ShouldBe(1);
            (await repository.GetInForceAsync(establishment, Now.AddDays(-3))).ShouldBeNull();
            (await repository.ExistsAsync(establishment, 2)).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Given_Preferences_Schedules_Names_And_Scheduled_When_ReadingBack_Then_Found()
    {
        var accessor = new EstablishmentContext();
        await using var context = CreateContext(accessor);
        var patient = Guid.NewGuid();
        var appointment = Guid.NewGuid();
        var offer = Guid.NewGuid();
        var preferences = new NotificationPreferenceRepository(context);
        var schedules = new AppointmentScheduleRepository(context);
        var names = new DisplayNameRepository(context);
        var scheduled = new ScheduledNotificationRepository(context);
        using (accessor.Use(null, patient))
        {
            await preferences.AddAsync(NotificationPreference.Create(patient));
            await schedules.AddAsync(AppointmentSchedule.Create(appointment, Now, Now));
            var name = DisplayNameProjection.Create(Guid.NewGuid(), DisplayNameProjection.Site, "Site", Now);
            await names.AddAsync(name);
            var reminder = ScheduledNotification.Create(NotificationKinds.Reminder, patient, Now, Guid.NewGuid(), Guid.NewGuid(), Now, appointment, "C");
            var sent = ScheduledNotification.Create(NotificationKinds.Confirmation, patient, Now, Guid.NewGuid(), Guid.NewGuid(), Now, appointment, "C");
            sent.MarkSent(Now);
            await scheduled.AddAsync(reminder);
            await scheduled.AddAsync(sent);
            await scheduled.AddAsync(ScheduledNotification.Create(NotificationKinds.WaitlistOffer, patient, Now, Guid.NewGuid(), Guid.NewGuid(), Now, waitlistOfferId: offer));
            await context.SaveChangesAsync();

            (await preferences.GetAsync(patient)).ShouldNotBeNull();
            (await schedules.GetAsync(appointment)).ShouldNotBeNull();
            (await names.GetAsync(name.Id)).ShouldNotBeNull();
            (await scheduled.FindAsync(appointment, NotificationKinds.Reminder, Now)).ShouldNotBeNull();
            (await scheduled.FindOfferAsync(offer)).ShouldNotBeNull();
            (await scheduled.ListScheduledAsync(appointment)).ShouldHaveSingleItem().Kind.ShouldBe(NotificationKinds.Reminder);
        }
    }
}
