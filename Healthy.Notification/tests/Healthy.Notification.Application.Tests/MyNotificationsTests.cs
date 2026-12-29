using Healthy.Notification.Application.Commands.MarkNotificationRead;
using Healthy.Notification.Application.Commands.UpdateMyNotificationPreferences;
using Healthy.Notification.Application.Queries.GetMyNotificationPreferences;
using Healthy.Notification.Application.Queries.ListMyNotifications;
using Healthy.Notification.Domain.Entities;
using Healthy.Shared.Domain.Common;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests;

/// <summary>Notifications de l'application et préférences (CT-16-019, 020).</summary>
public sealed class MyNotificationsTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private readonly Store _store = new();
    private readonly FakeClock _clock = new(new DateTime(2027, 1, 7, 9, 0, 0, DateTimeKind.Utc));

    private AppNotification Add(Guid patient, DateTime at, string body)
    {
        var notification = AppNotification.Create(patient, Guid.NewGuid(), "appointment_confirmed", "Titre", body, at, Guid.NewGuid(), null);
        _store.Applications.Add(notification);
        return notification;
    }

    [Fact]
    public async Task Given_MineAndOthers_When_Listing_Then_OnlyMineNewestFirstAndPaged()
    {
        Add(Me, _clock.Now.AddHours(-2), "ancienne");
        var recent = Add(Me, _clock.Now.AddHours(-1), "recente");
        Add(Guid.NewGuid(), _clock.Now, "autre");

        var result = await new ListMyNotificationsQueryHandler(new FakeUser(Me), _store).HandleAsync(new ListMyNotificationsQuery(1, 1), default);

        result.Value.TotalCount.ShouldBe(2);
        var item = result.Value.Items.ShouldHaveSingleItem();
        item.Id.ShouldBe(recent.Id);
        item.Body.ShouldBe("recente");
        item.Kind.ShouldBe("appointment_confirmed");
        item.AppointmentId.ShouldBe(recent.AppointmentId);
        item.ReadAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ReadAndUnreadOnSeveralPages_When_Listing_Then_UnreadCountCoversEveryPage()
    {
        Add(Me, _clock.Now.AddHours(-3), "non lue 1");
        Add(Me, _clock.Now.AddHours(-2), "non lue 2");
        Add(Me, _clock.Now.AddHours(-1), "lue").MarkRead(_clock.Now);
        Add(Guid.NewGuid(), _clock.Now, "autre patient");

        var result = await new ListMyNotificationsQueryHandler(new FakeUser(Me), _store).HandleAsync(new ListMyNotificationsQuery(1, 1), default);

        result.Value.TotalCount.ShouldBe(3);
        result.Value.UnreadCount.ShouldBe(2);
    }

    [Fact]
    public async Task Given_AccountWithoutPatient_When_Listing_Then_Empty()
    {
        Add(Me, _clock.Now, "x");

        var result = await new ListMyNotificationsQueryHandler(new FakeUser(null), _store).HandleAsync(new ListMyNotificationsQuery(1, 20), default);

        result.Value.TotalCount.ShouldBe(0);
        result.Value.UnreadCount.ShouldBe(0);
        result.Value.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_MyNotification_When_MarkingRead_Then_ReadAtIsSet()
    {
        var mine = Add(Me, _clock.Now, "x");

        var result = await new MarkNotificationReadCommandHandler(new FakeUser(Me), _store, _store, _clock).HandleAsync(new MarkNotificationReadCommand(mine.Id), default);

        result.IsSuccess.ShouldBeTrue();
        mine.ReadAt.ShouldBe(_clock.Now);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_UnknownOrSomeoneElses_When_MarkingRead_Then_NotFoundWithTheContractCode(bool unknown)
    {
        var other = Add(Guid.NewGuid(), _clock.Now, "x");

        var result = await new MarkNotificationReadCommandHandler(new FakeUser(Me), _store, _store, _clock)
            .HandleAsync(new MarkNotificationReadCommand(unknown ? Guid.NewGuid() : other.Id), default);

        result.Error.Code.ShouldBe("notification.not_found");
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        other.ReadAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NothingRecorded_When_ReadingPreferences_Then_Defaults()
    {
        var result = await new GetMyNotificationPreferencesQueryHandler(new FakeUser(Me), _store).HandleAsync(new GetMyNotificationPreferencesQuery(), default);

        result.Value.Reminders.ShouldBeTrue();
        result.Value.Email.ShouldBeTrue();
        _store.Preferences.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Preferences_When_UpdatingTwice_Then_OneRowWithTheLastChoices()
    {
        var handler = new UpdateMyNotificationPreferencesCommandHandler(new FakeUser(Me), _store, _store);

        await handler.HandleAsync(new UpdateMyNotificationPreferencesCommand(false, true), default);
        var result = await handler.HandleAsync(new UpdateMyNotificationPreferencesCommand(false, false), default);

        result.Value.Reminders.ShouldBeFalse();
        _store.Preferences.ShouldHaveSingleItem().Email.ShouldBeFalse();
        var read = await new GetMyNotificationPreferencesQueryHandler(new FakeUser(Me), _store).HandleAsync(new GetMyNotificationPreferencesQuery(), default);
        read.Value.Email.ShouldBeFalse();
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(true, null)]
    public async Task Given_MissingField_When_Updating_Then_InvalidPreferences(bool? reminders, bool? email)
    {
        var result = await new UpdateMyNotificationPreferencesCommandHandler(new FakeUser(Me), _store, _store)
            .HandleAsync(new UpdateMyNotificationPreferencesCommand(reminders, email), default);

        result.Error.Code.ShouldBe("notification.invalid_preferences");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        _store.Preferences.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AccountWithoutPatient_When_ReadingOrWritingPreferences_Then_Forbidden()
    {
        var read = await new GetMyNotificationPreferencesQueryHandler(new FakeUser(null), _store).HandleAsync(new GetMyNotificationPreferencesQuery(), default);
        var write = await new UpdateMyNotificationPreferencesCommandHandler(new FakeUser(null), _store, _store)
            .HandleAsync(new UpdateMyNotificationPreferencesCommand(true, true), default);

        read.Error.Category.ShouldBe(ErrorCategory.Forbidden);
        write.Error.Category.ShouldBe(ErrorCategory.Forbidden);
    }
}
