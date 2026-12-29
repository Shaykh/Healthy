using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>
/// La copie hors connexion suit ce que le serveur confirme depuis l'application (US-034 c2) : un ancien horaire enverrait le patient à la mauvaise
/// heure. La date de lecture reste celle de la dernière lecture ; un échec ou une issue inconnue ne change rien.
/// </summary>
public class AppointmentCacheUpdateTests
{
    private static readonly DateTimeOffset ReadAt = Now.AddDays(-1);

    private readonly FakeAppointmentApi _api = new();
    private readonly FakeDirectoryApi _directory = new();
    private readonly FakeTokens _tokens = new() { AccessToken = Jwt("sub-1") };
    private readonly InMemorySecureStore _store = new();
    private readonly StoredAppointmentCache _cache;
    private readonly IdempotencyKeys _keys = new();
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly AppointmentModel _initial = Appointment("RDV-1", 3);
    private readonly CachedAppointment _other = new(Guid.NewGuid(), "RDV-0", "Dr", "S", Now.AddDays(1), Now.AddDays(1).AddMinutes(30), "confirmed", Me, "Aya");

    public AppointmentCacheUpdateTests()
    {
        _cache = new StoredAppointmentCache(_store);
        _api.Appointment = ApiResult<AppointmentModel>.Success(_initial);
        _directory.Professional = ApiResult<ProfessionalProfileModel>.Success(new ProfessionalProfileModel(
            Professional, "Dr Aya", "Medecin", null, null, true, 15000, [], [],
            [new SiteModel(Site, Establishment, "Cabinet", "Niangon", null, null, null, null, null, null)], []));
    }

    private CachedAppointment Entry(AppointmentModel a) =>
        new(a.Id, a.Code, a.ProfessionalName, a.SiteName, a.Start, a.End, a.Status, a.PatientId, "Aya");

    private Task Seed(params CachedAppointment[] items) => _cache.SaveAsync(new CachedAppointments("sub-1", ReadAt, items));

    private async Task<IReadOnlyList<CachedAppointment>> Cached() => (await _cache.LoadAsync("sub-1"))!.Items;

    private async Task<BookingViewModel> BookingAsync(Guid? offer = null)
    {
        var model = new BookingViewModel(_api, _directory, PatientApi(), _tokens, _keys, _cache, _clock);
        await model.LoadAsync(new BookingRequest(Selection(), offer, offer is null ? null : Child));
        return model;
    }

    private async Task<RescheduleViewModel> RescheduleAsync()
    {
        var slots = new SlotPickerViewModel(new NoSlots(), new FakeDataSaving(), _clock);
        var model = new RescheduleViewModel(_api, _directory, PatientApi(), _tokens, _cache, _keys, slots, _clock);
        await model.LoadAsync(_initial.Id);
        model.Choose(new SlotModel(Guid.NewGuid(), Act, Site, Now.AddDays(9), Now.AddDays(9).AddMinutes(30)));
        return model;
    }

    private async Task<AppointmentDetailViewModel> CancellingAsync()
    {
        var model = new AppointmentDetailViewModel(_api, PatientApi(), _tokens, _cache, new FakeCalendar(), new FakeActions(), new DirectoryOptions(), new Payments.FakePaymentApi(), _clock);
        await model.LoadAsync(_initial.Id);
        model.AskCancel();
        model.Reason = "Secret";
        return model;
    }

    private void Booked(AppointmentModel appointment) => _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(appointment), []);

    [Fact]
    public async Task Given_ABooking_When_Confirmed_Then_ItAppearsInTheCopyAndTheReadDateIsKept()
    {
        await Seed(_other);
        Booked(Appointment("NEW", 5));

        await (await BookingAsync()).ConfirmAsync();

        (await Cached()).Select(i => i.Code).ShouldBe(["RDV-0", "NEW"]);
        (await Cached())[1].PersonName.ShouldBe("Aya");
        (await _cache.LoadAsync("sub-1"))!.SavedAt.ShouldBe(ReadAt);
        _store.Value!.ShouldNotContain("Consultation");
    }

    [Fact]
    public async Task Given_NoCopyYet_When_AnOfferIsAccepted_Then_TheAppointmentIsKeptWithTodaysDate()
    {
        Booked(Appointment("OFFER", 5, patient: Child));

        await (await BookingAsync(offer: Guid.NewGuid())).ConfirmAsync();

        (await Cached()).ShouldHaveSingleItem().PersonName.ShouldBe("Awa");
        (await _cache.LoadAsync("sub-1"))!.SavedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("gateway.upstream_unavailable", 502)]
    [InlineData("appointment.slot_unavailable", 409)]
    public async Task Given_ABookingWithoutSuccess_When_Confirmed_Then_TheCopyIsUnchanged(string code, int status)
    {
        await Seed(_other);
        _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Problem(code, status)), []);

        await (await BookingAsync()).ConfirmAsync();

        (await Cached()).ShouldBe([_other]);
    }

    [Fact]
    public async Task Given_ARescheduling_When_Confirmed_Then_TheCopyShowsTheNewTimeOnly()
    {
        await Seed(_other, Entry(_initial));
        var moved = _initial with { Start = Now.AddDays(9), End = Now.AddDays(9).AddMinutes(30) };
        _api.Reschedule = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(moved), []);

        await (await RescheduleAsync()).ConfirmAsync();

        (await Cached()).Select(i => i.Code).ShouldBe(["RDV-0", "RDV-1"]);
        (await Cached()).Single(i => i.Id == _initial.Id).Start.ShouldBe(Now.AddDays(9));
        (await _cache.LoadAsync("sub-1"))!.SavedAt.ShouldBe(ReadAt);
    }

    [Fact]
    public async Task Given_ARescheduledAppointmentNotYetCopied_When_Confirmed_Then_ItIsKeptWithItsPerson()
    {
        var moved = _initial with { Start = Now.AddDays(9), End = Now.AddDays(9).AddMinutes(30) };
        _api.Reschedule = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(moved), []);

        await (await RescheduleAsync()).ConfirmAsync();

        (await Cached()).ShouldHaveSingleItem().PersonName.ShouldBe("Aya");
    }

    [Theory]
    [InlineData("gateway.upstream_unavailable", 502)]
    [InlineData("appointment.invalid_transition", 409)]
    public async Task Given_AReschedulingWithoutSuccess_When_Confirmed_Then_TheCopyIsUnchanged(string code, int status)
    {
        await Seed(Entry(_initial));
        _api.Reschedule = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Problem(code, status)), []);

        await (await RescheduleAsync()).ConfirmAsync();

        (await Cached()).ShouldBe([Entry(_initial)]);
    }

    [Fact]
    public async Task Given_ACancellation_When_Confirmed_Then_TheAppointmentLeavesTheCopyAndTheReadDateIsKept()
    {
        await Seed(_other, Entry(_initial));
        _api.Cancelled = ApiResult<AppointmentModel>.Success(_initial with { Status = AppointmentStatuses.Cancelled });

        await (await CancellingAsync()).ConfirmCancelAsync();

        (await Cached()).ShouldBe([_other]);
        (await _cache.LoadAsync("sub-1"))!.SavedAt.ShouldBe(ReadAt);
        _store.Value!.ShouldNotContain("Secret");
    }

    [Fact]
    public async Task Given_ACancellationOfUnknownOutcome_When_Confirmed_Then_TheCopyIsUnchanged()
    {
        await Seed(Entry(_initial));
        _api.Cancelled = ApiResult<AppointmentModel>.Failure(Offline);

        await (await CancellingAsync()).ConfirmCancelAsync();

        (await Cached()).ShouldBe([Entry(_initial)]);
    }

    [Fact]
    public async Task Given_AnotherAccountSignedInMeanwhile_When_TheAnswerArrives_Then_NothingIsWritten()
    {
        _api.Book = _ =>
        {
            _tokens.AccessToken = Jwt("sub-2");
            return new BookingOutcome(ApiResult<AppointmentModel>.Success(Appointment("NEW", 5)), []);
        };

        await (await BookingAsync()).ConfirmAsync();

        _store.Value.ShouldBeNull();
    }

    private sealed class NoSlots : IAvailabilityApi
    {
        public Task<ApiResult<IReadOnlyList<SlotModel>>> ListSlotsAsync(Guid professionalId, Guid actId, Guid? siteId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
            Task.FromResult(ApiResult<IReadOnlyList<SlotModel>>.Success([]));
    }
}
