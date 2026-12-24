using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.Tests.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Récapitulatif et confirmation (US-031, US-032) : conditions, patient, clé d'idempotence, créneau pris, hors connexion.</summary>
public class BookingViewModelTests
{
    private readonly FakeAppointmentApi _api = new();
    private readonly FakePatientAccountApi _patients = PatientApi();
    private readonly FakeDirectoryApi _directory = new();
    private readonly FakeTokens _tokens = new();
    private readonly IdempotencyKeys _keys = new();

    public BookingViewModelTests()
    {
        _directory.Professional = ApiResult<ProfessionalProfileModel>.Success(new ProfessionalProfileModel(
            Professional, "Dr Aya", "Medecin", null, null, true, 15000, [], [],
            [new SiteModel(Site, Establishment, "Cabinet", "Niangon", "Yopougon", null, "Rue 12", null, null, null)], []));
    }

    private BookingViewModel Create() => new(_api, _directory, _patients, _tokens, _keys, new StoredAppointmentCache(new InMemorySecureStore()));

    private static BookingRequest Request(SlotSelectionModel? slot = null, Guid? offer = null, Guid? patient = null) => new(slot ?? Selection(), offer, patient);

    private void Cut() => _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Offline), []);

    [Fact]
    public async Task Given_AnyVisitor_When_Loading_Then_TheConditionsPractitionerPlaceAndTimeAreShown()
    {
        _tokens.AccessToken = null;
        var model = Create();
        var request = Request();

        await model.LoadAsync(request);

        model.HasConditions.ShouldBeTrue();
        model.ActLabel.ShouldBe("Consultation");
        model.FeeXof.ShouldBe(15000);
        model.FreeCancellationHours.ShouldBe(24);
        model.ProfessionalName.ShouldBe("Dr Aya");
        model.SiteName.ShouldBe("Niangon");
        model.SiteAddress.ShouldBe("Rue 12, Yopougon");
        model.When.ShouldBe(request.Slot.Start);
        model.IsSignedIn.ShouldBeFalse();
        model.Persons.ShouldBeEmpty();
        model.CanConfirm.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ASignedInPatient_When_Loading_Then_MyselfIsChosenAmongTheDependents()
    {
        var model = Create();

        await model.LoadAsync(Request());

        model.Persons.Select(p => p.Name).ShouldBe(["Aya", "Awa"]);
        model.SelectedPerson!.IsSelf.ShouldBeTrue();
        model.SelectedPerson.BookingPatientId.ShouldBeNull();
        model.CanConfirm.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AVisitorWhoSignsIn_When_ReturningToTheSameChoice_Then_TheChoiceIsKept()
    {
        _tokens.AccessToken = null;
        var model = Create();
        var request = Request();
        await model.LoadAsync(request);

        _tokens.AccessToken = "token";
        await model.LoadAsync(request);

        model.IsSignedIn.ShouldBeTrue();
        model.Persons.Count.ShouldBe(2);
        model.When.ShouldBe(request.Slot.Start);
    }

    [Fact]
    public async Task Given_ADependent_When_Confirming_Then_TheDependentIsSentAndTheAppointmentShown()
    {
        var model = Create();
        await model.LoadAsync(Request());
        model.SelectPerson(model.Persons[1]);

        await model.ConfirmAsync();

        _api.Booked.ShouldHaveSingleItem().Draft.PatientId.ShouldBe(Child);
        model.IsConfirmed.ShouldBeTrue();
        model.Confirmed!.Code.ShouldBe("RDV-1");
        model.CanConfirm.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AnOfferForMyChild_When_Confirming_Then_TheChildAndTheOfferAreSent()
    {
        var offer = Guid.NewGuid();
        var model = Create();

        await model.LoadAsync(Request(offer: offer, patient: Child));
        await model.ConfirmAsync();

        _api.Booked.Single().Draft.PatientId.ShouldBe(Child);
        _api.Booked.Single().Draft.WaitlistOfferId.ShouldBe(offer);
    }

    [Fact]
    public async Task Given_ANetworkCut_When_Retrying_Then_TheSameKeyIsReused()
    {
        var model = Create();
        await model.LoadAsync(Request());
        Cut();

        await model.ConfirmAsync();
        await model.ConfirmAsync();

        model.ErrorKey.ShouldBe("booking.offline");
        model.IsConfirmed.ShouldBeFalse();
        _api.Booked[1].Key.ShouldBe(_api.Booked[0].Key);
    }

    [Fact]
    public async Task Given_ANetworkCut_When_AnotherPersonIsChosen_Then_ANewKeyIsUsed()
    {
        var model = Create();
        await model.LoadAsync(Request());
        Cut();
        await model.ConfirmAsync();

        model.SelectPerson(model.Persons[1]);
        await model.ConfirmAsync();

        _api.Booked[1].Key.ShouldNotBe(_api.Booked[0].Key);
    }

    [Fact]
    public async Task Given_ANewScreenForTheSameChoice_When_Retrying_Then_TheKeyIsStillTheSame()
    {
        var request = Request();
        var first = Create();
        await first.LoadAsync(request);
        Cut();
        await first.ConfirmAsync();

        var second = Create();
        await second.LoadAsync(request);
        await second.ConfirmAsync();

        _api.Booked[1].Key.ShouldBe(_api.Booked[0].Key);
    }

    [Fact]
    public async Task Given_ATakenSlot_When_Confirming_Then_TheAlternativesAreOfferedAndChoosingOneRenewsTheKey()
    {
        var alternative = new SlotModel(Guid.NewGuid(), Act, Site, Selection(11).Start, Selection(11).Start.AddMinutes(30));
        var model = Create();
        await model.LoadAsync(Request());
        _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Problem("appointment.slot_unavailable")), [alternative]);

        await model.ConfirmAsync();

        model.IsSlotTaken.ShouldBeTrue();
        model.CanConfirm.ShouldBeFalse();
        model.ErrorKey.ShouldBe("errors.appointment.slot_unavailable");
        model.AlternativeDays.Single().Slots.ShouldHaveSingleItem().ShouldBe(alternative);

        model.ChooseAlternative(alternative);

        model.IsSlotTaken.ShouldBeFalse();
        model.HasError.ShouldBeFalse();
        model.When.ShouldBe(alternative.Start);
        _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(Appointment()), []);
        await model.ConfirmAsync();
        _api.Booked[1].Draft.Slot.SlotId.ShouldBe(alternative.Id);
        _api.Booked[1].Key.ShouldNotBe(_api.Booked[0].Key);
    }

    [Theory]
    [InlineData("appointment.too_many_upcoming")]
    [InlineData("appointment.patient_overlap")]
    public async Task Given_ARefusal_When_Confirming_Then_TheTranslatedMessageOfTheCode(string code)
    {
        var model = Create();
        await model.LoadAsync(Request());
        _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Failure(Problem(code)), []);

        await model.ConfirmAsync();

        model.ErrorKey.ShouldBe($"errors.{code}");
        model.IsSlotTaken.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AnActNotBookable_When_Loading_Then_NoConfirmation()
    {
        _api.Conditions = ApiResult<BookingConditionsModel>.Failure(Problem("appointment.not_bookable"));
        var model = Create();

        await model.LoadAsync(Request());

        model.ErrorKey.ShouldBe("errors.appointment.not_bookable");
        model.HasConditions.ShouldBeFalse();
        model.CanConfirm.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoConnection_When_Loading_Then_OfflineMessageAndNothingIsSent()
    {
        _api.Conditions = ApiResult<BookingConditionsModel>.Failure(Offline);
        var model = Create();

        await model.LoadAsync(Request());
        await model.ConfirmAsync();

        model.ErrorKey.ShouldBe("booking.offline");
        _api.Booked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ADirectoryOrPatientError_When_Loading_Then_ItIsReportedWithoutInventingData()
    {
        _directory.Professional = ApiResult<ProfessionalProfileModel>.Failure(Problem("directory.not_found", 404));
        _patients.Profile = ApiResult<PatientProfileModel>.Failure(Problem("patient.profile_not_found", 404));
        var model = Create();

        await model.LoadAsync(Request());

        model.ProfessionalName.ShouldBeEmpty();
        model.Persons.ShouldBeEmpty();
        model.ErrorKey.ShouldBe("errors.patient.profile_not_found");
        model.CanConfirm.ShouldBeFalse();
    }
}
