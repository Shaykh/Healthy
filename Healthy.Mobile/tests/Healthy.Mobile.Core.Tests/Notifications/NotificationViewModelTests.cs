using Healthy.Mobile.Core.Notifications;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Appointments;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Notifications;

/// <summary>Notifications et préférences (US-045, US-046).</summary>
public class NotificationViewModelTests
{
    private readonly FakeNotificationApi _api = new();
    private readonly FakeTokens _tokens = new();

    private static NotificationModel Note(Guid? appointment = null, Guid? offer = null, bool read = false) =>
        new(Guid.NewGuid(), "Titre", "Corps", appointment, offer, Now, read);

    private void Serve(params NotificationModel[] items) => _api.Page = ApiResult<NotificationPage>.Success(new NotificationPage(items, items.Length));

    private NotificationsViewModel List() => new(_api, _tokens);

    private NotificationPreferencesViewModel Preferences() => new(_api, _tokens);

    [Fact]
    public async Task Given_Notifications_When_Loading_Then_UnreadOnesAreDistinguished()
    {
        Serve(Note(), Note(read: true));
        var model = List();

        await model.LoadAsync();

        model.Items.Select(i => i.StatusKey).ShouldBe(["notifications.unread", "notifications.read"]);
        model.Items[0].IsUnread.ShouldBeTrue();
        model.IsEmpty.ShouldBeFalse();
    }

    /// <summary>ANO-17-011 : une seule annonce par chargement, aucune si rien n'a changé (retour sur l'écran : ni reconstruction, ni retour en haut).</summary>
    [Fact]
    public async Task Given_Notifications_When_LoadedAgain_Then_TheListIsAnnouncedOnlyWhenItChanges()
    {
        Serve(Note(), Note(read: true), Note());
        var model = List();
        var announced = new List<int>();
        model.Items.CollectionChanged += (_, _) => announced.Add(model.Items.Count);

        await model.LoadAsync();
        await model.LoadAsync();
        Serve(Note());
        await model.LoadAsync();

        announced.ShouldBe([3, 1]);
    }

    [Fact]
    public async Task Given_AnUnreadNotification_When_MarkedTwice_Then_SentOnce()
    {
        Serve(Note());
        var model = List();
        await model.LoadAsync();

        await model.MarkReadAsync(model.Items[0]);
        await model.MarkReadAsync(model.Items[0]);

        _api.Reads.Count.ShouldBe(1);
        model.Items[0].IsUnread.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ARefusal_When_Marking_Then_TheError()
    {
        Serve(Note());
        _api.Marked = ApiResult.Failure(Problem("notification.not_found", 404));
        var model = List();
        await model.LoadAsync();

        await model.MarkReadAsync(model.Items[0]);

        model.ErrorKey.ShouldBe("errors.notification.not_found");
        model.Items[0].IsUnread.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ANotificationWithALink_When_Opened_Then_TheTargetOfTheAppointmentOrTheOffer()
    {
        var appointment = Guid.NewGuid();
        var offer = Guid.NewGuid();
        Serve(Note(appointment), Note(offer: offer), Note());
        var model = List();
        await model.LoadAsync();

        (await model.OpenAsync(model.Items[0])).ShouldBe(new NotificationTarget(appointment, null));
        (await model.OpenAsync(model.Items[0])).ShouldBe(new NotificationTarget(appointment, null));
        (await model.OpenAsync(model.Items[1])).ShouldBe(new NotificationTarget(null, offer));
        (await model.OpenAsync(model.Items[2])).ShouldBeNull();
        _api.Reads.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Given_ASignedOutOrFailingPage_When_Loading_Then_TheStateIsExplicit()
    {
        _api.Page = ApiResult<NotificationPage>.Failure(Offline);
        var model = List();
        await model.LoadAsync();
        model.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
        model.IsEmpty.ShouldBeFalse();

        _tokens.AccessToken = null;
        await model.LoadAsync();

        model.IsSignedOut.ShouldBeTrue();
        model.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_Preferences_When_LoadedAndSaved_Then_TheChoicesAreSent()
    {
        _api.Preferences = ApiResult<NotificationPreferencesModel>.Success(new NotificationPreferencesModel(false, true));
        var model = Preferences();
        model.CanSave.ShouldBeFalse();

        await model.LoadAsync();
        model.Reminders.ShouldBeFalse();
        model.Reminders = true;
        await model.SaveAsync();

        _api.Saved.ShouldHaveSingleItem().ShouldBe(new NotificationPreferencesModel(true, true));
        model.SuccessKey.ShouldBe("preferences.saved");
    }

    [Fact]
    public async Task Given_AFailedRead_When_Saving_Then_NothingIsOverwritten()
    {
        _api.Preferences = ApiResult<NotificationPreferencesModel>.Failure(Offline);
        var model = Preferences();

        await model.LoadAsync();
        await model.SaveAsync();

        model.CanSave.ShouldBeFalse();
        _api.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ARefusedSave_When_Saving_Then_TheError()
    {
        _api.SaveAnswer = ApiResult<NotificationPreferencesModel>.Failure(Problem("notification.invalid_preferences", 400));
        var model = Preferences();
        await model.LoadAsync();

        await model.SaveAsync();

        model.ErrorKey.ShouldBe("errors.notification.invalid_preferences");
    }

    [Fact]
    public async Task Given_NoSession_When_OpeningThePreferences_Then_SignInRequested()
    {
        _tokens.AccessToken = null;
        var model = Preferences();

        await model.LoadAsync();

        model.IsSignedOut.ShouldBeTrue();
        model.CanSave.ShouldBeFalse();
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_AnEmailPreferenceNotShown_When_Saving_Then_TheValueReadIsSentBackUnchanged(bool email)
    {
        _api.Preferences = ApiResult<NotificationPreferencesModel>.Success(new NotificationPreferencesModel(true, email));
        var model = Preferences();
        await model.LoadAsync();
        model.Reminders = false;

        await model.SaveAsync();

        _api.Saved.ShouldHaveSingleItem().ShouldBe(new NotificationPreferencesModel(false, email));
    }

}
