using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.Tests.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Liste d'attente (US-037) : inscription, mes inscriptions, retrait, offre ouverte depuis une notification.</summary>
public class WaitlistViewModelTests
{
    private readonly FakeAppointmentApi _api = new();
    private readonly FakePatientAccountApi _patients = PatientApi();
    private readonly FakeTokens _tokens = new();
    private readonly IdempotencyKeys _keys = new();

    private WaitlistViewModel List() => new(_api, _patients, _tokens);

    private WaitlistJoinViewModel Join() => new(_api, _patients, _tokens, _keys);

    private WaitlistOfferViewModel Offer() => new(_api, _tokens);

    [Fact]
    public async Task Given_Entries_When_Loading_Then_EachWithItsPerson()
    {
        _api.Waitlist = ApiResult<IReadOnlyList<WaitlistEntryModel>>.Success([new WaitlistEntryModel(Guid.NewGuid(), Professional, Child, "Dr Aya", Now.AddDays(30))]);
        var model = List();

        await model.LoadAsync();

        model.Items.ShouldHaveSingleItem().PersonName.ShouldBe("Awa");
        model.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AnEntry_When_Leaving_Then_ItDisappears()
    {
        var entry = new WaitlistEntryModel(Guid.NewGuid(), Professional, Me, "Dr Aya", null);
        _api.Waitlist = ApiResult<IReadOnlyList<WaitlistEntryModel>>.Success([entry]);
        var model = List();
        await model.LoadAsync();

        await model.RemoveAsync(model.Items[0]);

        _api.Removed.ShouldBe([entry.Id]);
        model.Items.ShouldBeEmpty();
        model.SuccessKey.ShouldBe("waitlist.left");
        model.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ARefusedLeaveOrList_When_Acting_Then_TheError()
    {
        _api.Waitlist = ApiResult<IReadOnlyList<WaitlistEntryModel>>.Success([new WaitlistEntryModel(Guid.NewGuid(), Professional, Me, "Dr", null)]);
        _api.Left = ApiResult.Failure(Problem("appointment.waitlist_entry_not_found", 404));
        var model = List();
        await model.LoadAsync();

        await model.RemoveAsync(model.Items[0]);

        model.ErrorKey.ShouldBe("errors.appointment.waitlist_entry_not_found");
        model.Items.ShouldBeEmpty();
        model.IsEmpty.ShouldBeTrue();
        _api.Waitlist = ApiResult<IReadOnlyList<WaitlistEntryModel>>.Failure(Offline);
        await model.LoadAsync();
        model.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
        model.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ALeaveWithAnUnknownOutcome_When_Removing_Then_TheEntryStays()
    {
        _api.Waitlist = ApiResult<IReadOnlyList<WaitlistEntryModel>>.Success([new WaitlistEntryModel(Guid.NewGuid(), Professional, Me, "Dr", null)]);
        _api.Left = ApiResult.Failure(Offline);
        var model = List();
        await model.LoadAsync();

        await model.RemoveAsync(model.Items[0]);

        model.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_NoSession_When_OpeningTheScreens_Then_SignInIsRequested()
    {
        _tokens.AccessToken = null;
        var list = List();
        var join = Join();
        var offer = Offer();

        await list.LoadAsync();
        await join.LoadAsync(Professional, "Dr Aya");
        await offer.LoadAsync(Guid.NewGuid());

        list.IsSignedOut.ShouldBeTrue();
        join.IsSignedOut.ShouldBeTrue();
        offer.IsSignedOut.ShouldBeTrue();
        join.CanJoin.ShouldBeFalse();
        offer.Offer.ShouldBeNull();
    }

    [Fact]
    public async Task Given_APractitioner_When_Joining_Then_ForMyselfWithoutDeadline()
    {
        var model = Join();
        await model.LoadAsync(Professional, "Dr Aya");

        await model.JoinAsync();

        var sent = _api.Joins.ShouldHaveSingleItem();
        sent.Professional.ShouldBe(Professional);
        sent.Patient.ShouldBeNull();
        sent.Until.ShouldBeNull();
        model.SuccessKey.ShouldBe("waitlist.joined");
        model.CanJoin.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ADeadline_When_JoiningForMyChild_Then_TheEndOfThatDayInAbidjan()
    {
        var model = Join();
        await model.LoadAsync(Professional, "Dr Aya");
        model.SelectPerson(model.Persons[1]);
        model.HasDeadline = true;
        model.Deadline = new DateTime(2027, 1, 15);

        await model.JoinAsync();

        _api.Joins.Single().Patient.ShouldBe(Child);
        _api.Joins.Single().Until.ShouldBe(new DateTimeOffset(2027, 1, 15, 23, 59, 59, TimeSpan.Zero));
    }

    [Fact]
    public async Task Given_ANetworkCut_When_RetryingToJoin_Then_TheSameKey()
    {
        _api.Joined = ApiResult<WaitlistEntryModel>.Failure(Offline);
        var model = Join();
        await model.LoadAsync(Professional, "Dr Aya");

        await model.JoinAsync();
        await model.JoinAsync();

        model.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
        _api.Joins[1].Key.ShouldBe(_api.Joins[0].Key);
        model.CanJoin.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NoProfile_When_OpeningTheJoinScreen_Then_TheErrorAndNoJoin()
    {
        _patients.Profile = ApiResult<PatientProfileModel>.Failure(Problem("patient.profile_not_found", 404));
        var model = Join();

        await model.LoadAsync(Professional, "Dr Aya");
        await model.JoinAsync();

        model.ErrorKey.ShouldBe("errors.patient.profile_not_found");
        _api.Joins.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnOffer_When_Opened_Then_TheRecapAndTheBookingRequestForTheInvitedPatient()
    {
        var model = Offer();

        await model.LoadAsync(Guid.NewGuid());

        model.Offer!.ProfessionalName.ShouldBe("Dr Aya");
        var request = model.ToBookingRequest()!;
        request.OfferId.ShouldBe(model.Offer.Id);
        request.PreferredPatientId.ShouldBe(Child);
        request.Slot.ShouldBe(model.Offer.Slot);
    }

    [Theory]
    [InlineData("appointment.offer_expired", 409)]
    [InlineData("appointment.offer_taken", 409)]
    [InlineData("appointment.offer_not_found", 404)]
    public async Task Given_AnUnusableOffer_When_Opened_Then_TheTranslatedReasonAndNoBooking(string code, int status)
    {
        _api.Offer = ApiResult<WaitlistOfferModel>.Failure(Problem(code, status));
        var model = Offer();

        await model.LoadAsync(Guid.NewGuid());

        model.ErrorKey.ShouldBe($"errors.{code}");
        model.Offer.ShouldBeNull();
        model.ToBookingRequest().ShouldBeNull();
    }
}
