using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Créneaux de la fiche praticien (US-030, D10) : choix de l'acte, jours, créneaux (la réservation passe par le récapitulatif), données réduites, aucun créneau hors connexion.</summary>
public class SlotPickerViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 30, 0, TimeSpan.Zero);
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly ActModel Consultation = new(Guid.NewGuid(), "Consultation", 30, 15000, null, false, true);
    private static readonly ActModel Followup = new(Guid.NewGuid(), "Suivi", 45, 20000, null, false, true);

    private sealed class FakeAvailabilityApi : IAvailabilityApi
    {
        public Func<ApiResult<IReadOnlyList<SlotModel>>> Handler { get; set; } = () => ApiResult<IReadOnlyList<SlotModel>>.Success([]);

        public List<(Guid ProfessionalId, Guid ActId, Guid? SiteId, DateTimeOffset From, DateTimeOffset To)> Calls { get; } = [];

        public TaskCompletionSource? Gate { get; set; }

        public async Task<ApiResult<IReadOnlyList<SlotModel>>> ListSlotsAsync(Guid professionalId, Guid actId, Guid? siteId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
        {
            Calls.Add((professionalId, actId, siteId, from, to));
            var answer = Handler();
            await (Gate?.Task ?? Task.CompletedTask);
            return answer;
        }
    }

    private sealed class Settings : IDataSavingSettings
    {
        public bool ReducedData { get; set; }
    }

    private static SlotModel Slot(Guid actId, DateTimeOffset start, int minutes = 30) =>
        new(Guid.NewGuid(), actId, Guid.NewGuid(), start, start.AddMinutes(minutes));

    private static (SlotPickerViewModel Model, FakeAvailabilityApi Api, Settings Settings) Create()
    {
        var api = new FakeAvailabilityApi();
        var settings = new Settings();
        return (new SlotPickerViewModel(api, settings, new FixedTimeProvider(Now)), api, settings);
    }

    /// <summary>ANO-17-011 : la page reconstruit tous les créneaux à chaque annonce ; une annonce par jour figeait l'écran.</summary>
    [Fact]
    public async Task Given_SlotsOnSeveralDays_When_Loading_Then_TheDaysAreAnnouncedOnce()
    {
        var (model, api, _) = Create();
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([.. Enumerable.Range(0, 5).Select(day => Slot(Consultation.Id, Now.AddDays(day)))]);
        var announced = new List<int>();
        model.Days.CollectionChanged += (_, _) => announced.Add(model.Days.Count);

        await model.InitializeAsync(Professional, [Consultation]);

        announced.ShouldBe([5]);
    }

    [Fact]
    public async Task Given_SeveralActs_When_Initializing_Then_NoSlotIsLoadedUntilAnActIsChosen()
    {
        var (model, api, _) = Create();

        await model.InitializeAsync(Professional, [Consultation, Followup]);

        model.Acts.Count.ShouldBe(2);
        model.SelectedAct.ShouldBeNull();
        api.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ActsNotBookableOnline_When_Initializing_Then_OnlyBookableActsAreOffered()
    {
        var (model, api, _) = Create();
        var domicile = new ActModel(Guid.NewGuid(), "Visite à domicile", 60, 30000, null, false, false);

        await model.InitializeAsync(Professional, [Consultation, domicile]);

        model.Acts.ShouldHaveSingleItem().ShouldBe(Consultation);
        model.SelectedAct.ShouldBe(Consultation);
        api.Calls.ShouldHaveSingleItem().ActId.ShouldBe(Consultation.Id);
    }

    [Fact]
    public async Task Given_NoActBookableOnline_When_Initializing_Then_NoActAndNoSlotRequestIsMade()
    {
        var (model, api, _) = Create();

        await model.InitializeAsync(Professional, [new ActModel(Guid.NewGuid(), "Visite", 60, null, null, false, false)]);

        model.HasActs.ShouldBeFalse();
        api.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ASingleAct_When_Initializing_Then_ItIsChosenAndItsSlotsAreLoaded()
    {
        var (model, api, _) = Create();

        await model.InitializeAsync(Professional, [Consultation]);

        model.SelectedAct.ShouldBe(Consultation);
        api.Calls.ShouldHaveSingleItem().ActId.ShouldBe(Consultation.Id);
    }

    [Fact]
    public async Task Given_NoAct_When_Initializing_Then_TheListIsEmptyAndNothingIsCalled()
    {
        var (model, api, _) = Create();

        await model.InitializeAsync(Professional, []);

        model.HasActs.ShouldBeFalse();
        api.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NormalMode_When_ChoosingAnAct_Then_TheWindowIsSevenDaysFromTodayInAbidjan()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation, Followup]);

        await model.SelectActAsync(Followup);

        var call = api.Calls.Single();
        call.ProfessionalId.ShouldBe(Professional);
        call.ActId.ShouldBe(Followup.Id);
        call.From.ShouldBe(new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));
        (call.To - call.From).ShouldBe(TimeSpan.FromDays(7));
        model.WindowDays.ShouldBe(7);
    }

    [Fact]
    public async Task Given_ReducedDataMode_When_ChoosingAnAct_Then_TheWindowIsThreeDays()
    {
        var (model, api, settings) = Create();
        settings.ReducedData = true;
        await model.InitializeAsync(Professional, [Consultation]);

        var call = api.Calls.Single();
        (call.To - call.From).ShouldBe(TimeSpan.FromDays(3));
        model.WindowDays.ShouldBe(3);
    }

    [Fact]
    public async Task Given_Slots_When_Loaded_Then_TheyAreGroupedByDayAndSortedByStart()
    {
        var (model, api, _) = Create();
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success(
        [
            Slot(Consultation.Id, new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero)),
            Slot(Consultation.Id, new DateTimeOffset(2026, 12, 22, 14, 0, 0, TimeSpan.Zero)),
            Slot(Consultation.Id, new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero)),
        ]);

        await model.InitializeAsync(Professional, [Consultation]);

        model.Days.Select(d => d.Date).ShouldBe([new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 23)]);
        model.Days[0].Slots.Select(s => s.Start.Hour).ShouldBe([9, 14]);
        model.HasNoSlots.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoSlot_When_Loaded_Then_TheEmptyStateIsShown()
    {
        var (model, _, _) = Create();

        await model.InitializeAsync(Professional, [Consultation]);

        model.Days.ShouldBeEmpty();
        model.HasNoSlots.ShouldBeTrue();
        model.IsOffline.ShouldBeFalse();
        model.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ASlot_When_ChoosingIt_Then_ItIsSelectedAndNothingIsBookedByThePicker()
    {
        var (model, api, _) = Create();
        var slot = Slot(Consultation.Id, new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([slot]);
        await model.InitializeAsync(Professional, [Consultation]);
        var callsBefore = api.Calls.Count;

        model.SelectSlot(slot);

        model.SelectedSlot.ShouldBe(slot);
        api.Calls.Count.ShouldBe(callsBefore);
    }

    [Fact]
    public async Task Given_AnotherAct_When_Chosen_Then_TheSelectedSlotIsForgotten()
    {
        var (model, api, _) = Create();
        var slot = Slot(Consultation.Id, new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([slot]);
        await model.InitializeAsync(Professional, [Consultation, Followup]);
        await model.SelectActAsync(Consultation);
        model.SelectSlot(slot);

        await model.SelectActAsync(Followup);

        model.SelectedSlot.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoConnection_When_Loading_Then_NoSlotIsShownAndNothingComesFromACache()
    {
        var (model, api, _) = Create();
        var online = true;
        api.Handler = () => online
            ? ApiResult<IReadOnlyList<SlotModel>>.Success([Slot(Consultation.Id, new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero))])
            : ApiResult<IReadOnlyList<SlotModel>>.Failure(new ApiProblem { Status = 502, Code = "common.bad_gateway" });
        await model.InitializeAsync(Professional, [Consultation]);
        model.Days.Count.ShouldBe(1);

        online = false;
        await model.SelectActAsync(Consultation);

        model.IsOffline.ShouldBeTrue();
        model.Days.ShouldBeEmpty();
        model.HasNoSlots.ShouldBeFalse();
        model.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ABusinessError_When_Loading_Then_ItsMessageIsShownAndTheSlotsAreEmpty()
    {
        var (model, api, _) = Create();
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Failure(new ApiProblem { Status = 400, Code = "appointment.invalid_slot_query" });

        await model.InitializeAsync(Professional, [Consultation]);

        model.HasError.ShouldBeTrue();
        model.IsOffline.ShouldBeFalse();
        model.Days.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TheFirstWindow_When_Loaded_Then_PreviousIsUnavailableAndNextIsAvailable()
    {
        var (model, _, _) = Create();

        await model.InitializeAsync(Professional, [Consultation]);

        model.WindowStart.ShouldBe(new DateOnly(2026, 12, 22));
        model.CanGoBack.ShouldBeFalse();
        model.CanGoForward.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, 28)]
    [InlineData(true, 24)]
    public async Task Given_NoActChosenYet_When_Initialized_Then_TheWindowDatesAreAlreadyKnown(bool reducedData, int lastDay)
    {
        var (model, api, settings) = Create();
        settings.ReducedData = reducedData;

        await model.InitializeAsync(Professional, [Consultation, Followup]);

        api.Calls.ShouldBeEmpty();
        model.WindowStart.ShouldBe(new DateOnly(2026, 12, 22));
        model.WindowEnd.ShouldBe(new DateOnly(2026, 12, lastDay));
    }

    [Fact]
    public async Task Given_TheFirstWindow_When_MovingForward_Then_TheWindowEndFollows()
    {
        var (model, _, _) = Create();
        await model.InitializeAsync(Professional, [Consultation]);

        await model.MoveWindowAsync(1);

        model.WindowEnd.ShouldBe(new DateOnly(2027, 1, 4));
    }

    [Fact]
    public async Task Given_TheFirstWindow_When_MovingForward_Then_TheFollowingSevenDaysAreRequested()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation]);

        await model.MoveWindowAsync(1);

        var call = api.Calls.Last();
        call.From.ShouldBe(new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero));
        (call.To - call.From).ShouldBe(TimeSpan.FromDays(7));
        model.CanGoBack.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ASecondWindow_When_MovingBack_Then_TheWindowReturnsToToday()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation]);
        await model.MoveWindowAsync(1);

        await model.MoveWindowAsync(-1);

        api.Calls.Last().From.ShouldBe(new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));
        model.CanGoBack.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TheFirstWindow_When_MovingBack_Then_NothingIsRequested()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation]);

        await model.MoveWindowAsync(-1);

        api.Calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_AWindowAhead_When_AnotherActIsChosen_Then_TheWindowReturnsToToday()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation, Followup]);
        await model.SelectActAsync(Consultation);
        await model.MoveWindowAsync(1);

        await model.SelectActAsync(Followup);

        api.Calls.Last().From.ShouldBe(new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Given_ReducedData_When_MovingForward_Then_TheWindowMovesByThreeDays()
    {
        var (model, api, settings) = Create();
        settings.ReducedData = true;
        await model.InitializeAsync(Professional, [Consultation]);

        await model.MoveWindowAsync(1);

        api.Calls.Last().From.ShouldBe(new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Given_TheLargestBookingHorizon_When_Reached_Then_MovingForwardIsUnavailable()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation]);

        // 180 jours (horizon maximal d'un établissement) : 25 fenêtres de 7 jours, la 26e contient le 180e jour.
        for (var i = 0; i < 30; i++)
        {
            await model.MoveWindowAsync(1);
        }

        api.Calls.Last().From.ShouldBe(new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero).AddDays(175));
        model.CanGoForward.ShouldBeFalse();
    }

    [Fact]
    public void Given_TheViewModelContract_When_Inspecting_Then_ItOffersNoBookingAndNoCache()
    {
        var members = typeof(SlotPickerViewModel).GetMembers().Select(m => m.Name).ToList();
        members.ShouldNotContain(name => name.Contains("Book", StringComparison.OrdinalIgnoreCase));
        typeof(SlotPickerViewModel).GetConstructors().Single().GetParameters().Select(p => p.ParameterType)
            .ShouldNotContain(typeof(IDirectoryCache));
    }
    [Fact]
    public async Task Given_ASiteRestriction_When_Loading_Then_OnlyTheSlotsOfThoseSitesAreShown()
    {
        var (model, api, _) = Create();
        var kept = Slot(Consultation.Id, new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
        var other = Slot(Consultation.Id, new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([kept, other]);

        await model.InitializeAsync(Professional, [Consultation], siteIds: [kept.SiteId]);

        model.Days.SelectMany(d => d.Slots).ShouldHaveSingleItem().ShouldBe(kept);
    }


    /// <summary>ANO-17-011 : au retour du récapitulatif, les créneaux inchangés restent affichés sans être redessinés.</summary>
    [Fact]
    public async Task Given_UnchangedSlots_When_Refreshing_Then_NothingIsAnnouncedAndTheChoiceIsReleased()
    {
        var (model, api, _) = Create();
        var slot = Slot(Consultation.Id, Now.AddDays(1));
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([slot with { }]);
        await model.InitializeAsync(Professional, [Consultation, Followup]);
        await model.SelectActAsync(Consultation);
        model.SelectSlot(slot);
        var announced = 0;
        var loading = false;
        model.Days.CollectionChanged += (_, _) => announced++;
        model.PropertyChanged += (_, _) => loading |= model.IsLoading;

        await model.RefreshAsync();

        api.Calls.Count.ShouldBe(2);
        announced.ShouldBe(0);
        loading.ShouldBeFalse("an indicator would shift the slots already shown");
        model.SelectedAct.ShouldBe(Consultation);
        model.SelectedSlot.ShouldBeNull();
        model.Days[0].GetHashCode().ShouldBe(new SlotDayModel(model.Days[0].Date, [slot]).GetHashCode());
        model.Days[0].Equals(null).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ASlotTakenMeanwhile_When_Refreshing_Then_ItDisappears()
    {
        var (model, api, _) = Create();
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([Slot(Consultation.Id, Now.AddDays(1))]);
        await model.InitializeAsync(Professional, [Consultation]);
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([]);

        await model.RefreshAsync();

        model.Days.ShouldBeEmpty();
        model.HasNoSlots.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_AFailure_When_Refreshing_Then_NoStaleSlotRemains(bool offline)
    {
        var (model, api, _) = Create();
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([Slot(Consultation.Id, Now.AddDays(1))]);
        await model.InitializeAsync(Professional, [Consultation]);
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Failure(offline ? BookingData.Offline : BookingData.Problem("common.internal", 500));

        await model.RefreshAsync();

        model.Days.ShouldBeEmpty();
        model.IsOffline.ShouldBe(offline);
        model.HasError.ShouldBe(!offline);
    }

    [Fact]
    public async Task Given_ReducedDataTurnedOn_When_Refreshing_Then_TheShorterWindowIsLoadedAfresh()
    {
        var (model, api, settings) = Create();
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([Slot(Consultation.Id, Now.AddDays(1))]);
        await model.InitializeAsync(Professional, [Consultation]);
        settings.ReducedData = true;

        await model.RefreshAsync();

        model.WindowDays.ShouldBe(SlotPickerViewModel.ReducedDays);
        (api.Calls[^1].To - api.Calls[^1].From).ShouldBe(TimeSpan.FromDays(SlotPickerViewModel.ReducedDays));
    }

    [Fact]
    public async Task Given_NoActChosen_When_Refreshing_Then_NothingIsRequested()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation, Followup]);

        await model.RefreshAsync();

        api.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnotherActChosenMeanwhile_When_TheFirstAnswerArrivesLate_Then_ItIsIgnored()
    {
        var (model, api, _) = Create();
        await model.InitializeAsync(Professional, [Consultation, Followup]);
        var gate = new TaskCompletionSource();
        api.Gate = gate;
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([Slot(Consultation.Id, Now.AddDays(1))]);
        var late = model.SelectActAsync(Consultation);
        api.Gate = null;
        api.Handler = () => ApiResult<IReadOnlyList<SlotModel>>.Success([Slot(Followup.Id, Now.AddDays(2))]);
        await model.SelectActAsync(Followup);

        gate.SetResult();
        await late;

        model.Days.Single().Slots.Single().ActId.ShouldBe(Followup.Id);
        model.IsLoading.ShouldBeFalse();
    }
}
