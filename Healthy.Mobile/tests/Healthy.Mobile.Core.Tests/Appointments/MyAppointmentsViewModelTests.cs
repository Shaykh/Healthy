using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Mes rendez-vous (US-034) : à venir puis passés, par personne ; cache daté et propre au compte hors connexion.</summary>
public class MyAppointmentsViewModelTests
{
    private readonly FakeAppointmentApi _api = new();
    private readonly FakePatientAccountApi _patients = PatientApi();
    private readonly StoredAppointmentCache _cache = new(new InMemorySecureStore());

    private MyAppointmentsViewModel Create(SessionService session) => new(_api, _patients, session, _cache, new FixedTimeProvider(Now));

    private static CachedAppointment Cached(string code, int days) =>
        new(Guid.NewGuid(), code, "Dr", "S", Now.AddDays(days), Now.AddDays(days).AddMinutes(30), "confirmed", Me, "Aya");

    private void ServeBoth() => _api.Mine = upcoming => ApiResult<AppointmentListing>.Success(upcoming
        ? new AppointmentListing([Appointment("U1", 6), Appointment("C1", 7, patient: Child)], 2)
        : new AppointmentListing([Appointment("P1", -10)], 1));

    private static async Task<SessionService> UnlockedOfflineAsync(FakeAuthenticationService authentication)
    {
        authentication.NextRefresh = new RefreshResult(RefreshStatus.Unavailable);
        var session = new SessionService(authentication, new InMemoryTokenStore { Session = new StoredSession("r", Now) }, new FakeDeviceUnlock(), new FixedTimeProvider(Now));
        await session.UnlockAsync();
        return session;
    }

    [Fact]
    public async Task Given_AppointmentsForMeAndMyChild_When_Loading_Then_UpcomingThenPastGroupedByPerson()
    {
        ServeBoth();
        var (session, _) = await SignedInAsync();
        var model = Create(session);

        await model.LoadAsync();

        model.Groups.Select(g => $"{g.SectionKey}|{g.PersonName}").ShouldBe(["appointments.upcoming|Aya", "appointments.upcoming|Awa", "appointments.past|Aya"]);
        model.Groups[1].Cards.ShouldHaveSingleItem().Appointment.Code.ShouldBe("C1");
        model.IsEmpty.ShouldBeFalse();
        model.IsFromCache.ShouldBeFalse();
        model.IsSignedOut.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ASuccessfulLoad_When_TheCacheIsRead_Then_OnlyTheUpcomingOnesWithTheirPerson()
    {
        ServeBoth();
        var (session, _) = await SignedInAsync();

        await Create(session).LoadAsync();

        var cached = (await _cache.LoadAsync("sub-1"))!;
        cached.SavedAt.ShouldBe(Now);
        cached.Items.Select(i => i.Code).ShouldBe(["U1", "C1"]);
        cached.Items[1].PersonName.ShouldBe("Awa");
    }

    [Fact]
    public async Task Given_NoConnection_When_Loading_Then_TheDatedCacheShowsTheNextAppointmentsOnly()
    {
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now.AddDays(-1), [Cached("U1", 6), Cached("OLD", -2)]));
        _api.Mine = _ => ApiResult<AppointmentListing>.Failure(Offline);
        var (session, _) = await SignedInAsync();
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now.AddDays(-1), [Cached("U1", 6), Cached("OLD", -2)]));
        var model = Create(session);

        await model.LoadAsync();

        model.IsOffline.ShouldBeTrue();
        model.IsFromCache.ShouldBeTrue();
        model.CachedAt.ShouldBe(Now.AddDays(-1));
        model.Groups.SelectMany(g => g.Cards).Select(c => c.Appointment.Code).ShouldBe(["U1"]);
        model.Groups[0].PersonName.ShouldBe("Aya");
        model.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoConnectionAndNoCache_When_Loading_Then_NothingIsAffirmedAboutTheAppointments()
    {
        _api.Mine = _ => ApiResult<AppointmentListing>.Failure(Offline);
        var (session, _) = await SignedInAsync();
        var model = Create(session);

        await model.LoadAsync();

        model.IsOffline.ShouldBeTrue();
        model.IsFromCache.ShouldBeFalse();
        model.IsOfflineWithoutCopy.ShouldBeTrue();
        model.IsEmpty.ShouldBeFalse("without a copy the application does not know whether there are appointments");
    }

    [Fact]
    public async Task Given_NoConnectionAndACopyWithNothingUpcoming_When_Loading_Then_TheEmptyListIsDated()
    {
        _api.Mine = _ => ApiResult<AppointmentListing>.Failure(Offline);
        var (session, _) = await SignedInAsync();
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now.AddDays(-3), [Cached("OLD", -2)]));
        var model = Create(session);

        await model.LoadAsync();

        model.IsEmpty.ShouldBeTrue();
        model.IsOfflineWithoutCopy.ShouldBeFalse();
        model.IsFromCache.ShouldBeTrue();
        model.CachedAt.ShouldBe(Now.AddDays(-3));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_NoCopyShownOffline_When_BackOnlineOrSignedOut_Then_TheStateIsReset(bool signOut)
    {
        _api.Mine = _ => ApiResult<AppointmentListing>.Failure(Offline);
        var (session, _) = await SignedInAsync();
        var model = Create(session);
        await model.LoadAsync();

        if (signOut)
        {
            await session.SignOutAsync();
        }
        else
        {
            _api.Mine = _ => ApiResult<AppointmentListing>.Success(new AppointmentListing([], 0));
        }

        await model.LoadAsync();

        model.IsOfflineWithoutCopy.ShouldBeFalse();
        model.IsSignedOut.ShouldBe(signOut);
        model.IsEmpty.ShouldBe(!signOut);
    }

    [Fact]
    public async Task Given_NoSessionAndNoDeviceUnlock_When_Loading_Then_SignInRequestedAndNothingFromTheCache()
    {
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now, [Cached("X", 1)]));
        var model = Create(new SessionService(new FakeAuthenticationService(), new InMemoryTokenStore(), new FakeDeviceUnlock(), new FixedTimeProvider(Now)));

        await model.LoadAsync();

        model.IsSignedOut.ShouldBeTrue();
        model.Groups.ShouldBeEmpty();
        _api.ListCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ADeviceUnlockedOffline_When_Loading_Then_TheCacheIsShown()
    {
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now.AddDays(-1), [Cached("X", 1)]));
        var model = Create(await UnlockedOfflineAsync(new FakeAuthenticationService()));

        await model.LoadAsync();

        model.IsSignedOut.ShouldBeFalse();
        model.IsFromCache.ShouldBeTrue();
        model.Groups.Single().Cards.Single().Appointment.Code.ShouldBe("X");
        _api.ListCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ADeviceUnlockedOfflineAndTheNetworkBack_When_Loading_Then_TheTokenIsRefreshedAndTheServerRead()
    {
        ServeBoth();
        var authentication = new FakeAuthenticationService();
        var session = await UnlockedOfflineAsync(authentication);
        authentication.NextRefresh = new RefreshResult(RefreshStatus.Succeeded, new AuthTokens(Jwt("sub-1"), "r2"));
        var model = Create(session);

        await model.LoadAsync();

        model.IsFromCache.ShouldBeFalse();
        model.Groups.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Given_ACacheOfAnotherAccount_When_Offline_Then_ItIsNotShown()
    {
        _api.Mine = _ => ApiResult<AppointmentListing>.Failure(Offline);
        var (session, _) = await SignedInAsync();
        await _cache.SaveAsync(new CachedAppointments("someone-else", Now, [Cached("X", 1)]));
        var model = Create(session);

        await model.LoadAsync();

        model.Groups.ShouldBeEmpty();
        model.IsFromCache.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AnAppointmentError_When_Loading_Then_ItIsReported()
    {
        _api.Mine = _ => ApiResult<AppointmentListing>.Failure(Problem("appointment.patient_not_found", 404));
        var (session, _) = await SignedInAsync();
        var model = Create(session);

        await model.LoadAsync();

        model.ErrorKey.ShouldBe("errors.appointment.patient_not_found");
        model.IsEmpty.ShouldBeFalse();
        model.IsFromCache.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ThePastAndTheProfileCannotBeRead_When_Loading_Then_UpcomingIsShownWithTheError()
    {
        _api.Mine = upcoming => upcoming
            ? ApiResult<AppointmentListing>.Success(new AppointmentListing([Appointment("U1")], 1))
            : ApiResult<AppointmentListing>.Failure(Problem("common.internal", 500));
        _patients.Profile = ApiResult<PatientProfileModel>.Failure(Offline);
        var (session, _) = await SignedInAsync();
        var model = Create(session);

        await model.LoadAsync();

        model.Groups.ShouldHaveSingleItem().PersonName.ShouldBeEmpty();
        model.ErrorKey.ShouldBe("errors.common.internal");
    }

    [Fact]
    public async Task Given_TwoLoadsAtOnce_When_BothEnd_Then_TheListIsNotDoubled()
    {
        ServeBoth();
        var (session, _) = await SignedInAsync();
        var model = Create(session);
        _api.ListGate = new TaskCompletionSource();

        var first = model.LoadAsync();
        var second = model.LoadAsync();
        _api.ListGate.SetResult();
        await Task.WhenAll(first, second);

        model.Groups.SelectMany(g => g.Cards).Count().ShouldBe(3);
        model.IsBusy.ShouldBeFalse();
    }

    /// <summary>ANO-17-011 : au retour sur l'écran, une liste inchangée n'est ni annoncée ni redessinée, et l'indicateur ne la décale pas.</summary>
    [Fact]
    public async Task Given_AnUnchangedList_When_ComingBack_Then_NothingIsRedrawn()
    {
        var mine = new AppointmentListing([Appointment("U1", 6), Appointment("C1", 7, patient: Child)], 2);
        _api.Mine = upcoming => ApiResult<AppointmentListing>.Success(upcoming ? mine with { Items = [.. mine.Items.Select(a => a with { })] } : new AppointmentListing([], 0));
        var (session, _) = await SignedInAsync();
        var model = Create(session);
        var announced = 0;
        var firstLoads = new List<bool>();
        model.Groups.CollectionChanged += (_, _) => announced++;
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.IsFirstLoad))
            {
                firstLoads.Add(model.IsFirstLoad);
            }
        };

        await model.LoadAsync();
        await model.LoadAsync();

        announced.ShouldBe(1);
        firstLoads.ShouldBe([true, false]);
    }

    [Fact]
    public async Task Given_ACancelledAppointment_When_ComingBack_Then_TheListIsAnnouncedOnceMore()
    {
        var first = Appointment("U1", 6);
        _api.Mine = upcoming => ApiResult<AppointmentListing>.Success(upcoming ? new AppointmentListing([first], 1) : new AppointmentListing([], 0));
        var (session, _) = await SignedInAsync();
        var model = Create(session);
        await model.LoadAsync();
        var announced = 0;
        model.Groups.CollectionChanged += (_, _) => announced++;
        first = first with { Status = AppointmentStatuses.Cancelled };

        await model.LoadAsync();

        announced.ShouldBe(1);
        model.Groups.Single().Cards.Single().Appointment.Status.ShouldBe(AppointmentStatuses.Cancelled);
    }

    [Fact]
    public void Given_Groups_When_ComparedOrEnumerated_Then_TheirCardsCount()
    {
        var card = new AppointmentCardModel(Appointment("U1"), "Aya");
        var group = new AppointmentGroup("s", "Aya", [card]);
        var same = new AppointmentGroup("s", "Aya", [card with { }]);

        group.Equals(same).ShouldBeTrue();
        group.GetHashCode().ShouldBe(same.GetHashCode());
        group.Equals(new AppointmentGroup("s", "Aya", [])).ShouldBeFalse();
        group.Equals(null).ShouldBeFalse();
        group.ToList().ShouldBe([card]);
        ((System.Collections.IEnumerable)group).Cast<object>().Count().ShouldBe(1);
    }
}
