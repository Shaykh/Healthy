using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Cache chiffré : valeur illisible, écriture en échec et effacement de session sans course avec une écriture en cours.</summary>
public class AppointmentSecureCacheTests
{
    private readonly InMemorySecureStore _store = new();

    private static CachedAppointments Copy(string code = "A") =>
        new("sub-1", Now, [new CachedAppointment(Guid.NewGuid(), code, "Dr", "S", Now.AddDays(1), Now.AddDays(1), "confirmed", Me, "Aya")]);

    [Fact]
    public async Task Given_AValueThatCannotBeDecrypted_When_Loaded_Then_NoCopyAndTheValueIsErased()
    {
        var cache = new StoredAppointmentCache(_store);
        await cache.SaveAsync(Copy());
        _store.ReadFailure = new InvalidOperationException("Keystore key lost.");

        (await cache.LoadAsync("sub-1")).ShouldBeNull();

        _store.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Given_AnUnreadableContent_When_Loaded_Then_ItIsErased()
    {
        await _store.SetAsync("{");

        (await new StoredAppointmentCache(_store).LoadAsync(null)).ShouldBeNull();

        _store.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Given_AWriteThatFails_When_Saving_Then_NoErrorAndNoOutdatedCopyRemains()
    {
        var cache = new StoredAppointmentCache(_store);
        await cache.SaveAsync(Copy("OLD"));
        _store.WriteFailure = new InvalidOperationException("Keystore unavailable.");

        await cache.SaveAsync(Copy("NEW"));

        _store.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Given_AWriteInProgress_When_TheSessionIsCleared_Then_NothingRemains()
    {
        var cache = new StoredAppointmentCache(_store);
        _store.WriteGate = new TaskCompletionSource();
        var write = cache.SaveAsync(Copy());

        cache.Clear();
        _store.WriteGate.SetResult();
        await write;

        _store.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Given_AnUpdateWaitingForAWrite_When_TheSessionIsCleared_Then_ItWritesNothing()
    {
        var cache = new StoredAppointmentCache(_store);
        _store.WriteGate = new TaskCompletionSource();
        var write = cache.SaveAsync(Copy());
        var update = cache.UpdateAsync("sub-1", _ => Copy("LATE"));

        cache.Clear();
        _store.WriteGate.SetResult();
        await Task.WhenAll(write, update);

        _store.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ASignOutDuringTheListRead_When_TheAnswerArrives_Then_NothingIsCopied()
    {
        var cache = new StoredAppointmentCache(_store);
        var api = new FakeAppointmentApi
        {
            Mine = upcoming => ApiAnswer(upcoming),
            ListGate = new TaskCompletionSource(),
        };
        var (session, _) = await SignedInAsync();
        AppointmentSessionCleanup.Attach(session, () => cache);
        var model = new MyAppointmentsViewModel(api, PatientApi(), session, cache, new FixedTimeProvider(Now));

        var load = model.LoadAsync();
        await session.SignOutAsync();
        api.ListGate.SetResult();
        await load;

        _store.Value.ShouldBeNull();
    }

    private static Healthy.Mobile.Core.Patients.ApiResult<AppointmentListing> ApiAnswer(bool upcoming) =>
        Healthy.Mobile.Core.Patients.ApiResult<AppointmentListing>.Success(new AppointmentListing(upcoming ? [Appointment()] : [], upcoming ? 1 : 0));
}
