using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Tests.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Clés d'idempotence, cache daté, effacement avec la session et fichier iCalendar (CT-16-013, CT-16-018).</summary>
public class AppointmentLocalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private sealed record Intent(Guid Slot, Guid? Patient);

    [Fact]
    public void Given_TheSameIntent_When_AskedAgain_Then_TheSameKeyAndAnotherChoiceGetsAnother()
    {
        var keys = new IdempotencyKeys();
        var slot = Guid.NewGuid();

        var first = keys.For(new Intent(slot, null));

        keys.For(new Intent(slot, null)).ShouldBe(first);
        keys.For(new Intent(slot, Guid.NewGuid())).ShouldNotBe(first);
    }

    [Theory]
    [InlineData(502, "gateway.upstream_unavailable", true)]
    [InlineData(500, "common.internal", true)]
    [InlineData(401, "auth.unauthenticated", true)]
    [InlineData(429, "common.too_many_requests", true)]
    [InlineData(409, "idempotency.in_progress", true)]
    [InlineData(409, "appointment.slot_unavailable", false)]
    [InlineData(400, "appointment.invalid_slot", false)]
    public void Given_AnAnswer_When_Settled_Then_TheKeyIsKeptOnlyIfARetryIsUseful(int status, string code, bool kept)
    {
        var keys = new IdempotencyKeys();
        var intent = new Intent(Guid.NewGuid(), null);
        var first = keys.For(intent);

        keys.Settle(intent, new ApiProblem { Status = status, Code = code });

        (keys.For(intent) == first).ShouldBe(kept);
    }

    [Fact]
    public void Given_ASuccess_When_Settled_Then_TheKeyIsForgotten()
    {
        var keys = new IdempotencyKeys();
        var intent = new Intent(Guid.NewGuid(), null);
        var first = keys.For(intent);

        keys.Settle(intent, null);

        keys.For(intent).ShouldNotBe(first);
    }

    private static CachedAppointments Sample(string? owner) => new(owner, Now,
    [
        new CachedAppointment(Guid.NewGuid(), "RDV-1", "Dr Aya", "Niangon", Now.AddDays(2), Now.AddDays(2).AddMinutes(30), "confirmed", new Guid("fee00000-0000-0000-0000-000000000000"), "Awa"),
    ]);

    [Fact]
    public async Task Given_ACache_When_SavedThenLoadedByItsOwner_Then_TheDateIsKept()
    {
        var cache = new StoredAppointmentCache(new InMemorySecureStore());

        await cache.SaveAsync(Sample("sub-1"));

        (await cache.LoadAsync("sub-1"))!.SavedAt.ShouldBe(Now);
        (await cache.LoadAsync(null)).ShouldNotBeNull("offline after a restart, no token is available");
        (await cache.LoadAsync("sub-2")).ShouldBeNull("the cache belongs to one account");
    }

    [Fact]
    public async Task Given_ACachedAppointment_When_Serialized_Then_NoActNoReasonNoAmount()
    {
        var store = new InMemorySecureStore();
        await new StoredAppointmentCache(store).SaveAsync(Sample("sub-1"));

        // Les noms des champs, pas le JSON entier : un identifiant hexadécimal peut contenir « fee ».
        using var document = System.Text.Json.JsonDocument.Parse(store.Value!);
        var names = document.RootElement.GetProperty("Items")[0].EnumerateObject().Select(p => p.Name)
            .Concat(document.RootElement.EnumerateObject().Select(p => p.Name))
            .ToList();

        foreach (var forbidden in new[] { "Act", "Reason", "Amount", "Fee" })
        {
            names.ShouldNotContain(n => n.Contains(forbidden, StringComparison.OrdinalIgnoreCase), forbidden);
        }
    }

    [Fact]
    public async Task Given_NothingOrACorruptedContent_When_Loaded_Then_NoCache()
    {
        var store = new InMemorySecureStore();
        var cache = new StoredAppointmentCache(store);

        (await cache.LoadAsync(null)).ShouldBeNull();
        await store.SetAsync("{");
        (await cache.LoadAsync(null)).ShouldBeNull();
        await store.SetAsync("null");
        (await cache.LoadAsync(null)).ShouldBeNull();
    }

    [Fact]
    public async Task Given_AnAttachedSession_When_SignedOutOrSignedInAgain_Then_TheCacheIsCleared()
    {
        var cache = new StoredAppointmentCache(new InMemorySecureStore());
        var session = new SessionService(new FakeAuthenticationService(), new InMemoryTokenStore(), new FakeDeviceUnlock(), new FixedTimeProvider(Now));
        var others = 0;
        AppointmentSessionCleanup.Attach(session, () => cache, () => others++);

        await cache.SaveAsync(Sample(null));
        await session.SignInAsync();
        (await cache.LoadAsync(null)).ShouldBeNull("a new sign-in may be another account");

        await cache.SaveAsync(Sample(null));
        await session.SignOutAsync();
        (await cache.LoadAsync(null)).ShouldBeNull("sign-out and account deletion empty the cache");
        others.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ASession_When_UnlockedOfflineThenCleared_Then_TheUnlockFlagFollows()
    {
        var authentication = new FakeAuthenticationService { NextRefresh = new RefreshResult(RefreshStatus.Unavailable) };
        var store = new InMemoryTokenStore { Session = new StoredSession("refresh", Now) };
        var session = new SessionService(authentication, store, new FakeDeviceUnlock(), new FixedTimeProvider(Now));

        session.IsDeviceUnlocked.ShouldBeFalse();
        (await session.UnlockAsync()).ShouldBe(UnlockResult.Unavailable);
        session.IsDeviceUnlocked.ShouldBeTrue();
        await session.SignOutAsync();
        session.IsDeviceUnlocked.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ARefusedUnlock_When_Unlocking_Then_TheCacheStaysClosed()
    {
        var store = new InMemoryTokenStore { Session = new StoredSession("refresh", Now) };
        var session = new SessionService(new FakeAuthenticationService(), store, new FakeDeviceUnlock { Next = UnlockOutcome.Denied }, new FixedTimeProvider(Now));

        await session.UnlockAsync();

        session.IsDeviceUnlocked.ShouldBeFalse();
    }

    [Fact]
    public void Given_AnAppointment_When_TheCalendarFileIsBuilt_Then_NeutralTitlePractitionerPlaceAndUtcTimes()
    {
        var id = Guid.NewGuid();

        var ics = ICalendarFile.Build(id, "Rendez-vous Seneya", "Dr Aya", "Niangon", Now, Now.AddMinutes(30), Now);

        ics.ShouldStartWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n");
        ics.ShouldEndWith("END:VEVENT\r\nEND:VCALENDAR\r\n");
        ics.ShouldContain($"UID:{id}@seneya\r\n");
        ics.ShouldContain("DTSTART:20261224T100000Z\r\n");
        ics.ShouldContain("DTEND:20261224T103000Z\r\n");
        ics.ShouldContain("SUMMARY:Rendez-vous Seneya\r\n");
        ics.ShouldContain("LOCATION:Niangon\r\n");
        ics.ShouldContain("DESCRIPTION:Dr Aya\r\n");
    }

    [Fact]
    public void Given_SpecialCharacters_When_TheCalendarFileIsBuilt_Then_TheyAreEscaped()
    {
        var ics = ICalendarFile.Build(Guid.NewGuid(), "t", "a\\b;c,d\r\ne\nf\rg", "site", Now, Now, Now);

        ics.ShouldContain("DESCRIPTION:a\\\\b\\;c\\,d\\ne\\nf\\ng\r\n");
    }

    [Fact]
    public void Given_ALongAccentedPlace_When_TheCalendarFileIsBuilt_Then_EveryLineHoldsIn75Octets()
    {
        var place = new string('é', 120);

        var ics = ICalendarFile.Build(Guid.NewGuid(), "t", "p", place, Now, Now, Now);

        ics.Split("\r\n").ShouldAllBe(line => System.Text.Encoding.UTF8.GetByteCount(line) <= 75);
        ics.Replace("\r\n ", string.Empty).ShouldContain("LOCATION:" + place);
    }
    [Fact]
    public async Task Given_ACachedAppointment_When_TheAccountDeletionIsRequested_Then_TheCacheIsEmptied()
    {
        var cache = new StoredAppointmentCache(new InMemorySecureStore());
        var (session, _) = await BookingData.SignedInAsync();
        AppointmentSessionCleanup.Attach(session, () => cache);
        await cache.SaveAsync(Sample("sub-1"));
        var patients = BookingData.PatientApi();
        var model = new Healthy.Mobile.Core.ViewModels.AccountDeletionViewModel(patients, session, new FakeAppointmentApi());
        model.AskConfirmationCommand.Execute(null);

        (await model.ConfirmAsync()).ShouldBeTrue();

        (await cache.LoadAsync("sub-1")).ShouldBeNull();
    }

}
