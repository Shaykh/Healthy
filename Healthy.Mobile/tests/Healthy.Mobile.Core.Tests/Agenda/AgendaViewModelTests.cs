using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Establishments;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Agenda;

/// <summary>Agenda de Seneya Pro en lecture seule (US-041, D12) : limité au praticien connecté, choix du praticien pour le secrétariat, cache daté hors connexion.</summary>
public class AgendaViewModelTests
{
    // Mardi 22 décembre 2026, 09:30 à Abidjan (UTC+0).
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 30, 0, TimeSpan.Zero);
    private static readonly Guid Clinic = ActiveEstablishmentTests.Clinic;
    private static readonly Guid Own = ActiveEstablishmentTests.ProfessionalId;

    private sealed class FakeAgendaApi : IAgendaApi
    {
        public Func<ApiResult<IReadOnlyList<AgendaItem>>> Handler { get; set; } = () => ApiResult<IReadOnlyList<AgendaItem>>.Success([]);

        public List<(Guid? ProfessionalId, DateTimeOffset From, DateTimeOffset To)> Calls { get; } = [];

        public ApiResult<IReadOnlyList<AgendaPractitionerModel>> Practitioners { get; set; } = ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Success(
            [new AgendaPractitionerModel(Own, "Dr Kouassi"), new AgendaPractitionerModel(Guid.NewGuid(), "Dr Yao")]);

        public List<Guid?> ResourceCalls { get; } = [];

        public Task<ApiResult<IReadOnlyList<AgendaPractitionerModel>>> ListPractitionersAsync(Guid? professionalId = null, CancellationToken cancellationToken = default)
        {
            ResourceCalls.Add(professionalId);
            return Task.FromResult(Practitioners);
        }

        public Task<ApiResult<IReadOnlyList<AgendaItem>>> GetAgendaAsync(Guid? professionalId, DateTimeOffset from, DateTimeOffset to, Guid? siteId = null, CancellationToken cancellationToken = default)
        {
            Calls.Add((professionalId, from, to));
            return Task.FromResult(Handler());
        }
    }

    private sealed class MemoryCache : IAgendaCache
    {
        public Dictionary<Guid, CachedAgenda> Entries { get; } = [];

        public CachedAgenda? Load(Guid establishmentId) => Entries.GetValueOrDefault(establishmentId);

        public int Generation => 0;

        public void Save(Guid establishmentId, CachedAgenda agenda, int? generation = null) => Entries[establishmentId] = agenda;

        public void Clear() => Entries.Clear();
    }

    private static AgendaItem Item(AgendaItemKind kind, int day, int hour, string? status = null) =>
        new(kind, new DateTimeOffset(2026, 12, day, hour, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, day, hour + 1, 0, 0, TimeSpan.Zero), Guid.NewGuid(), true, status, null);

    private static (AgendaViewModel Model, FakeAgendaApi Api, MemoryCache Cache, FakeAgendaApi Agenda) Create(string role, Guid? stored = null)
    {
        var tokens = new ActiveEstablishmentTests.Tokens { AccessToken = ActiveEstablishmentTests.TokenFor((Clinic, [role])) };
        var establishment = new ActiveEstablishmentService(tokens, new ActiveEstablishmentTests.MemoryStore { Value = stored });
        var api = new FakeAgendaApi();
        var cache = new MemoryCache();
        return (new AgendaViewModel(api, establishment, cache, new FixedTimeProvider(Now)), api, cache, api);
    }

    [Fact]
    public async Task Given_APractitioner_When_Loading_Then_OnlyTheirOwnAgendaIsRequested()
    {
        var (model, api, _, _) = Create("practitioner");

        await model.InitializeAsync();

        api.Calls.ShouldHaveSingleItem().ProfessionalId.ShouldBe(Own);
        model.CanChoosePractitioner.ShouldBeFalse();
        model.Practitioners.ShouldBeEmpty();
        model.ProfessionalName.ShouldBe("Dr Kouassi");
        api.ResourceCalls.ShouldHaveSingleItem().ShouldBe(Own);
    }

    [Fact]
    public async Task Given_AReplacement_When_Loading_Then_OnlyTheirOwnAgendaIsRequested()
    {
        var (model, api, _, _) = Create("replacement");

        await model.InitializeAsync();

        api.Calls.ShouldHaveSingleItem().ProfessionalId.ShouldBe(Own);
    }

    [Theory]
    [InlineData("secretary")]
    [InlineData("reception")]
    [InlineData("establishment_admin")]
    public async Task Given_StaffRole_When_Loading_Then_ThePractitionersAreOfferedAndNoAgendaIsLoadedBeforeAChoice(string role)
    {
        var (model, api, _, _) = Create(role);

        await model.InitializeAsync();

        model.CanChoosePractitioner.ShouldBeTrue();
        model.Practitioners.Select(p => p.DisplayName).ShouldBe(["Dr Kouassi", "Dr Yao"]);
        model.NeedsPractitionerChoice.ShouldBeTrue();
        api.Calls.ShouldBeEmpty();
        api.ResourceCalls.ShouldHaveSingleItem().ShouldBeNull();
    }

    [Fact]
    public async Task Given_TheSecretary_When_ChoosingAPractitioner_Then_TheirAgendaIsLoaded()
    {
        var (model, api, _, _) = Create("secretary");
        await model.InitializeAsync();
        var chosen = model.Practitioners[1].Id;

        await model.SelectPractitionerAsync(chosen);

        api.Calls.ShouldHaveSingleItem().ProfessionalId.ShouldBe(chosen);
        model.NeedsPractitionerChoice.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TheResourcesAreRefused_When_TheSecretaryOpensTheAgenda_Then_AnErrorIsShown()
    {
        var (model, _, _, agenda) = Create("secretary");
        agenda.Practitioners = ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Failure(new ApiProblem { Status = 403, Code = "appointment.agenda_not_allowed" });

        await model.InitializeAsync();

        model.HasError.ShouldBeTrue();
        model.Practitioners.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoActiveEstablishment_When_Loading_Then_TheChoiceOfAnEstablishmentIsAsked()
    {
        var tokens = new ActiveEstablishmentTests.Tokens
        {
            AccessToken = ActiveEstablishmentTests.TokenFor((Clinic, ["practitioner"]), (ActiveEstablishmentTests.Office, ["practitioner"])),
        };
        var establishment = new ActiveEstablishmentService(tokens, new ActiveEstablishmentTests.MemoryStore());
        var api = new FakeAgendaApi();
        var model = new AgendaViewModel(api, establishment, new MemoryCache(), new FixedTimeProvider(Now));

        await model.InitializeAsync();

        model.ErrorKey.ShouldBe("agenda.choose_establishment");
        api.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_DayView_When_Loading_Then_TheWindowIsTodayInAbidjan()
    {
        var (model, api, _, _) = Create("practitioner");

        await model.InitializeAsync();

        var call = api.Calls.Single();
        call.From.ShouldBe(new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));
        (call.To - call.From).ShouldBe(TimeSpan.FromDays(1));
        model.Days.ShouldHaveSingleItem().Date.ShouldBe(new DateOnly(2026, 12, 22));
    }

    [Fact]
    public async Task Given_WeekView_When_Loading_Then_TheWeekStartsOnMondayAndHasSevenDays()
    {
        var (model, api, _, _) = Create("practitioner");
        await model.InitializeAsync();

        await model.SetViewAsync(AgendaView.Week);

        var call = api.Calls.Last();
        call.From.ShouldBe(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero));
        (call.To - call.From).ShouldBe(TimeSpan.FromDays(7));
        model.Days.Count.ShouldBe(7);
        model.Days[0].Date.DayOfWeek.ShouldBe(DayOfWeek.Monday);
    }

    [Fact]
    public async Task Given_Items_When_Loading_Then_TheyAreGroupedByDayAndSortedByStart()
    {
        var (model, api, _, _) = Create("practitioner");
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Success(
        [
            Item(AgendaItemKind.Block, 22, 14),
            Item(AgendaItemKind.Availability, 22, 8),
            Item(AgendaItemKind.Appointment, 22, 10, "confirmed"),
        ]);

        await model.InitializeAsync();

        model.Days.Single().Items.Select(i => i.Kind).ShouldBe([AgendaItemKind.Availability, AgendaItemKind.Appointment, AgendaItemKind.Block]);
        model.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NothingPlanned_When_Loading_Then_TheEmptyStateIsShown()
    {
        var (model, _, _, _) = Create("practitioner");

        await model.InitializeAsync();

        model.IsEmpty.ShouldBeTrue();
        model.IsOffline.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ANextPeriod_When_Shifting_Then_TheDateMovesByTheViewLength()
    {
        var (model, api, _, _) = Create("practitioner");
        await model.InitializeAsync();

        await model.ShiftAsync(1);
        model.Date.ShouldBe(new DateOnly(2026, 12, 23));
        await model.SetViewAsync(AgendaView.Week);
        await model.ShiftAsync(-1);

        model.Date.ShouldBe(new DateOnly(2026, 12, 16));
        api.Calls.Last().From.ShouldBe(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Given_ASuccessfulLoad_When_Loaded_Then_TheAgendaIsCachedWithTheDateOfTheData()
    {
        var (model, api, cache, _) = Create("practitioner");
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Success([Item(AgendaItemKind.Availability, 22, 8)]);

        await model.InitializeAsync();

        var cached = cache.Entries[Clinic];
        cached.SavedAt.ShouldBe(Now);
        cached.Snapshot.ProfessionalId.ShouldBe(Own);
        cached.Snapshot.Items.Count.ShouldBe(1);
        model.IsFromCache.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ABlockWithAReason_When_Cached_Then_TheReasonIsNotStored()
    {
        var (model, api, cache, _) = Create("practitioner");
        var block = Item(AgendaItemKind.Block, 22, 8) with { Label = "Hospitalisation" };
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Success([block, Item(AgendaItemKind.Availability, 22, 10)]);

        await model.InitializeAsync();

        model.Days.SelectMany(d => d.Items).Single(i => i.Kind == AgendaItemKind.Block).Label.ShouldBe("Hospitalisation");
        var cached = cache.Entries[Clinic].Snapshot.Items;
        cached.Count.ShouldBe(2);
        cached.Single(i => i.Kind == AgendaItemKind.Block).Label.ShouldBeNull();
        System.Text.Json.JsonSerializer.Serialize(cache.Entries[Clinic]).ShouldNotContain("Hospitalisation");
    }

    [Fact]
    public async Task Given_ADayShown_When_GoingToToday_Then_TheDateIsTodayInAbidjanAndTheAgendaIsRead()
    {
        var (model, api, _, _) = Create("practitioner");
        await model.ShiftAsync(-1);

        await model.GoToTodayAsync();

        model.Date.ShouldBe(new DateOnly(2026, 12, 22));
        api.Calls.Last().From.ShouldBe(new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Given_ATokenWithoutProfessionalIdentity_When_ALonePractitionerLoads_Then_NoProfessionalIsReportedAndNothingIsRequested()
    {
        var tokens = new ActiveEstablishmentTests.Tokens { AccessToken = JwtClaimsTests.Token($$"""{"establishments":[{"id":"{{Clinic}}","roles":["practitioner"]}]}""") };
        var api = new FakeAgendaApi();
        var model = new AgendaViewModel(api, new ActiveEstablishmentService(tokens, new ActiveEstablishmentTests.MemoryStore()), new MemoryCache(), new FixedTimeProvider(Now));

        await model.RefreshAsync();

        model.ErrorKey.ShouldBe("agenda.no_professional");
        api.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoConnectionAndACachedAgenda_When_Loading_Then_TheCacheIsShownWithItsDate()
    {
        var (model, api, cache, _) = Create("practitioner");
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Success([Item(AgendaItemKind.Availability, 22, 8)]);
        await model.InitializeAsync();
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = 502, Code = "common.bad_gateway" });

        await model.RefreshAsync();

        model.IsOffline.ShouldBeTrue();
        model.IsFromCache.ShouldBeTrue();
        model.CachedAt.ShouldBe(Now);
        model.Days.Single().Items.Count.ShouldBe(1);
        model.HasError.ShouldBeFalse();
        cache.Entries[Clinic].SavedAt.ShouldBe(Now);
    }

    [Fact]
    public async Task Given_NoConnectionAndNoCache_When_Loading_Then_TheOfflineEmptyStateIsShown()
    {
        var (model, api, _, _) = Create("practitioner");
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = 503, Code = "common.unavailable" });

        await model.InitializeAsync();

        model.IsOffline.ShouldBeTrue();
        model.IsFromCache.ShouldBeFalse();
        model.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ACacheOfAnotherPractitioner_When_OfflineForTheSecretary_Then_ItIsNotShown()
    {
        var (model, api, cache, _) = Create("secretary");
        cache.Entries[Clinic] = new CachedAgenda(
            new AgendaSnapshot(Clinic, Guid.NewGuid(), new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero), [Item(AgendaItemKind.Availability, 22, 8)]),
            Now.AddHours(-1));
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = 502, Code = "common.bad_gateway" });
        await model.InitializeAsync();

        await model.SelectPractitionerAsync(Own);

        model.IsFromCache.ShouldBeFalse();
        model.Days.SelectMany(d => d.Items).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ABusinessError_When_Loading_Then_ItsMessageIsShownAndTheCacheIsKept()
    {
        var (model, api, cache, _) = Create("practitioner");
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Success([Item(AgendaItemKind.Availability, 22, 8)]);
        await model.InitializeAsync();
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = 403, Code = "appointment.agenda_not_allowed" });

        await model.RefreshAsync();

        model.HasError.ShouldBeTrue();
        model.IsOffline.ShouldBeFalse();
        cache.Entries.ShouldContainKey(Clinic);
    }

    [Fact]
    public void Given_TheAgendaViewModel_When_Inspecting_Then_ItIsReadOnly()
    {
        var names = typeof(AgendaViewModel).GetMethods().Select(m => m.Name).Concat(typeof(IAgendaApi).GetMethods().Select(m => m.Name)).ToList();
        names.ShouldNotContain(n => n.Contains("Create", StringComparison.Ordinal) || n.Contains("Delete", StringComparison.Ordinal)
            || n.Contains("Block", StringComparison.Ordinal) || n.Contains("Update", StringComparison.Ordinal));
    }
    [Fact]
    public async Task Given_AnAppointmentWithItsAct_When_Cached_Then_TheCodeIsKeptButNotTheAct()
    {
        var (model, api, cache, _) = Create("practitioner");
        var appointment = Item(AgendaItemKind.Appointment, 22, 8, "confirmed") with { Label = "Echographie", Code = "RDV-7" };
        api.Handler = () => ApiResult<IReadOnlyList<AgendaItem>>.Success([appointment]);

        await model.InitializeAsync();

        model.Days.SelectMany(d => d.Items).ShouldHaveSingleItem().Label.ShouldBe("Echographie");
        var cached = cache.Entries[Clinic].Snapshot.Items.ShouldHaveSingleItem();
        cached.Code.ShouldBe("RDV-7");
        cached.Label.ShouldBeNull();
        System.Text.Json.JsonSerializer.Serialize(cache.Entries[Clinic]).ShouldNotContain("Echographie");
    }

}
