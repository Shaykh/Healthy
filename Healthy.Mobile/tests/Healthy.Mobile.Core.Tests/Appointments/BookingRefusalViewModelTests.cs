using System.Net;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.Tests.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Refus de consentement et de profil incomplet à la réservation, au déplacement et à l'inscription (US-003 c1, US-005 c1).</summary>
public class BookingRefusalViewModelTests
{
    private readonly FakeAppointmentApi _api = new();
    private readonly FakePatientAccountApi _patients = PatientApi();
    private readonly FakeDirectoryApi _directory = new();
    private readonly IdempotencyKeys _keys = new();

    private static Core.Api.ApiProblem Consent => Problem("appointment.consent_required");

    private static Core.Api.ApiProblem Incomplete(params string[] fields) => Problem("appointment.profile_incomplete") with { MissingFields = fields };

    private async Task<BookingViewModel> BookingAsync()
    {
        var model = new BookingViewModel(_api, _directory, _patients, new FakeTokens(), _keys, new StoredAppointmentCache(new InMemorySecureStore()));
        await model.LoadAsync(new BookingRequest(Selection()));
        return model;
    }

    private void RefuseBooking(Core.Api.ApiProblem problem) =>
        _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(problem), []);

    [Fact]
    public async Task Given_NoConsent_When_Booking_Then_TheRefusalIsExplainedAndTheRetryUsesANewKey()
    {
        RefuseBooking(Consent);
        var model = await BookingAsync();

        await model.ConfirmAsync();

        model.Refusal.ShouldNotBeNull().IsConsent.ShouldBeTrue();
        model.ErrorKey.ShouldBeEmpty();
        model.CanConfirm.ShouldBeTrue();
        await model.ConfirmAsync();
        _api.Booked[1].Key.ShouldNotBe(_api.Booked[0].Key);
    }

    [Fact]
    public async Task Given_MyIncompleteProfile_When_Booking_Then_TheMissingFieldsAndARetryWithANewKey()
    {
        RefuseBooking(Incomplete("gender", "dateOfBirth"));
        var model = await BookingAsync();

        await model.ConfirmAsync();

        var refusal = model.Refusal.ShouldNotBeNull();
        refusal.IsConsent.ShouldBeFalse();
        refusal.MissingFieldKeys.ShouldBe(["profile.field.gender", "profile.field.dateOfBirth"]);
        refusal.DependentId.ShouldBeNull();
        await model.ConfirmAsync();
        _api.Booked[1].Key.ShouldNotBe(_api.Booked[0].Key);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_AnIncompleteDependent_When_Booking_Then_TheirRecordIsTargetedAccordingToMyRole(bool legal)
    {
        _patients.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success(
            [new PatientProfileModel { Id = Child, FirstName = "Awa", LegalRepresentative = legal }]);
        RefuseBooking(Incomplete("gender"));
        var model = await BookingAsync();
        model.SelectPerson(model.Persons[1]);

        await model.ConfirmAsync();

        var refusal = model.Refusal.ShouldNotBeNull();
        refusal.DependentId.ShouldBe(Child);
        refusal.CanEdit.ShouldBe(legal);
        model.SelectPerson(model.Persons[0]);
        model.Refusal.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ARefusal_When_ComingBackToTheSameChoice_Then_ThePersonAndSlotAreKept()
    {
        RefuseBooking(Incomplete());
        var model = new BookingViewModel(_api, _directory, _patients, new FakeTokens(), _keys, new StoredAppointmentCache(new InMemorySecureStore()));
        var request = new BookingRequest(Selection());
        await model.LoadAsync(request);
        model.SelectPerson(model.Persons[1]);
        await model.ConfirmAsync();
        model.Refusal.ShouldNotBeNull().MissingFieldKeys.ShouldBeEmpty();

        await model.LoadAsync(request);

        model.Refusal.ShouldBeNull();
        model.SelectedPerson!.RealId.ShouldBe(Child);
        model.When.ShouldBe(request.Slot.Start);
    }

    [Fact]
    public async Task Given_NoConsent_When_Rescheduling_Then_TheChosenSlotStaysAndTheRetryUsesANewKey()
    {
        var appointment = Appointment();
        _api.Appointment = ApiResult<AppointmentModel>.Success(appointment);
        _api.Reschedule = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Consent), []);
        _directory.Professional = ApiResult<ProfessionalProfileModel>.Success(new ProfessionalProfileModel(
            Professional, "Dr Aya", "Medecin", null, null, true, 15000, [], [],
            [new SiteModel(Site, Establishment, "Cabinet", "Niangon", null, null, null, null, null, null)], []));
        var model = new RescheduleViewModel(_api, _directory, _patients, new FakeTokens(), new StoredAppointmentCache(new InMemorySecureStore()), _keys,
            new SlotPickerViewModel(new NoSlots(), new FakeDataSaving(), new FixedTimeProvider(Now)));
        await model.LoadAsync(appointment.Id);
        var slot = new SlotModel(Guid.NewGuid(), Act, Site, Now.AddDays(7), Now.AddDays(7).AddMinutes(30));
        model.Choose(slot);

        await model.ConfirmAsync();

        model.Refusal.ShouldNotBeNull().IsConsent.ShouldBeTrue();
        model.ErrorKey.ShouldBeEmpty();
        model.ChosenSlot.ShouldBe(slot);
        await model.ConfirmAsync();
        _api.Rescheduled[1].Key.ShouldNotBe(_api.Rescheduled[0].Key);
        model.Choose(slot);
        model.Refusal.ShouldBeNull();
    }

    [Theory]
    [InlineData("appointment.consent_required")]
    [InlineData("appointment.profile_incomplete")]
    public async Task Given_ARefusal_When_JoiningTheWaitlist_Then_TheRetryUsesANewKeyAndThePersonIsKeptOnReturn(string code)
    {
        _api.Joined = ApiResult<WaitlistEntryModel>.Failure(Problem(code));
        var model = new WaitlistJoinViewModel(_api, _patients, new FakeTokens(), _keys);
        await model.LoadAsync(Professional, "Dr Aya");
        model.SelectPerson(model.Persons[1]);

        await model.JoinAsync();

        model.Refusal.ShouldNotBeNull().IsConsent.ShouldBe(code == "appointment.consent_required");
        model.ErrorKey.ShouldBeEmpty();
        await model.JoinAsync();
        _api.Joins[1].Key.ShouldNotBe(_api.Joins[0].Key);

        await model.LoadAsync(Professional, "Dr Aya");
        model.SelectedPerson!.RealId.ShouldBe(Child);
        model.Refusal.ShouldBeNull();

        await model.LoadAsync(Guid.NewGuid(), "Dr Koffi");
        model.SelectedPerson!.IsSelf.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AProblemJsonWithMissingFields_When_Booking_Then_TheClientReadsThem()
    {
        var http = new RecordingHandler(_ => RecordingHandler.Problem(HttpStatusCode.Conflict, "appointment.profile_incomplete",
            ",\"missingFields\":[\"firstName\",\"lastName\",\"dateOfBirth\",\"gender\"]"));

        var outcome = await new AppointmentApi(http.Client()).BookAsync(new BookingDraft(Selection(), null, null), Guid.NewGuid());

        outcome.Result.Problem!.MissingFields.ShouldBe(["firstName", "lastName", "dateOfBirth", "gender"]);
    }

    private sealed class NoSlots : IAvailabilityApi
    {
        public Task<ApiResult<IReadOnlyList<SlotModel>>> ListSlotsAsync(Guid professionalId, Guid actId, Guid? siteId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
            Task.FromResult(ApiResult<IReadOnlyList<SlotModel>>.Success([]));
    }
}
