using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Establishments;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Agenda;

/// <summary>Raccourci « Prochain rendez-vous » de Seneya Pro (D18) : fenêtres bornées, statuts à venir, hors connexion, praticien à choisir.</summary>
public class AgendaNextAppointmentTests
{
    // Mardi 22 décembre 2026, 09:30 à Abidjan (UTC+0).
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 30, 0, TimeSpan.Zero);

    private sealed class Api : IAgendaApi
    {
        public List<AgendaItem> Items { get; } = [];

        public ApiProblem? Problem { get; set; }

        public List<(DateTimeOffset From, DateTimeOffset To)> Calls { get; } = [];

        public Task<ApiResult<IReadOnlyList<AgendaPractitionerModel>>> ListPractitionersAsync(Guid? professionalId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Success([]));

        public Task<ApiResult<IReadOnlyList<AgendaItem>>> GetAgendaAsync(Guid? professionalId, DateTimeOffset from, DateTimeOffset to, Guid? siteId = null, CancellationToken cancellationToken = default)
        {
            Calls.Add((from, to));
            return Task.FromResult(Problem is { } problem
                ? ApiResult<IReadOnlyList<AgendaItem>>.Failure(problem)
                : ApiResult<IReadOnlyList<AgendaItem>>.Success(Items.Where(i => i.Start >= from && i.Start < to).ToList()));
        }
    }

    private static AgendaItem Appointment(DateTimeOffset start, string status = "confirmed", AgendaItemKind kind = AgendaItemKind.Appointment) =>
        new(kind, start, start.AddMinutes(30), null, false, status, null);

    private static (AgendaViewModel Model, Api Api) Create(string role = "practitioner")
    {
        var tokens = new ActiveEstablishmentTests.Tokens { AccessToken = ActiveEstablishmentTests.TokenFor((ActiveEstablishmentTests.Clinic, [role])) };
        var api = new Api();
        var establishment = new ActiveEstablishmentService(tokens, new ActiveEstablishmentTests.MemoryStore());
        return (new AgendaViewModel(api, establishment, new StoredAgendaCache(new MemoryStore()), new FixedTimeProvider(Now)), api);
    }

    private sealed class MemoryStore : Core.Directory.IKeyValueStore
    {
        private readonly Dictionary<string, string> _values = [];

        public string? Get(string key) => _values.GetValueOrDefault(key);

        public void Set(string key, string value) => _values[key] = value;

        public void Remove(string key) => _values.Remove(key);
    }

    [Fact]
    public async Task Given_AnAppointmentBeyondTheShownWeek_When_AskingForTheNextOne_Then_ItsDayIsOpened()
    {
        var (model, api) = Create();
        api.Items.Add(Appointment(Now.AddHours(-1)));
        api.Items.Add(Appointment(Now.AddDays(1), "cancelled"));
        api.Items.Add(Appointment(Now.AddDays(2), kind: AgendaItemKind.Block));
        api.Items.Add(Appointment(Now.AddDays(90), "pending_payment"));
        api.Items.Add(Appointment(Now.AddDays(60)));
        await model.SetViewAsync(AgendaView.Week);
        api.Calls.Clear();

        await model.GoToNextAppointmentAsync();

        model.Date.ShouldBe(new DateOnly(2027, 2, 20));
        model.View.ShouldBe(AgendaView.Day);
        model.Days.ShouldHaveSingleItem().Items.ShouldHaveSingleItem();
        model.HasSuccess.ShouldBeFalse();
        // Deux fenêtres de 42 jours, puis la lecture du jour trouvé.
        api.Calls.Count.ShouldBe(3);
        api.Calls.ShouldAllBe(c => c.To - c.From <= TimeSpan.FromDays(42));
    }

    [Fact]
    public async Task Given_NoUpcomingAppointment_When_AskingForTheNextOne_Then_ThePeriodIsKeptAndItIsSaid()
    {
        var (model, api) = Create();
        await model.RefreshAsync();
        var day = model.Date;
        api.Calls.Clear();

        await model.GoToNextAppointmentAsync();

        model.Date.ShouldBe(day);
        model.SuccessKey.ShouldBe("agenda.no_next_appointment");
        // Cinq fenêtres couvrent l'horizon maximal de réservation (180 jours).
        api.Calls.Count.ShouldBe(AgendaViewModel.NextAppointmentWindows);
        (api.Calls[^1].To - api.Calls[0].From).ShouldBeGreaterThan(TimeSpan.FromDays(180));
    }

    [Theory]
    [InlineData("gateway.upstream_unavailable", 502, "agenda.next_offline")]
    [InlineData("appointment.agenda_not_allowed", 403, "errors.appointment.agenda_not_allowed")]
    public async Task Given_AFailure_When_AskingForTheNextOne_Then_ItIsSaidAndThePeriodIsKept(string code, int status, string key)
    {
        var (model, api) = Create();
        var day = model.Date;
        api.Problem = new ApiProblem { Code = code, Status = status };

        await model.GoToNextAppointmentAsync();

        model.ErrorKey.ShouldBe(key);
        model.Date.ShouldBe(day);
        model.IsLoading.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ASecretaryWithoutPractitioner_When_AskingForTheNextOne_Then_NothingIsRead()
    {
        var (model, api) = Create("secretary");

        await model.GoToNextAppointmentAsync();

        model.NeedsPractitionerChoice.ShouldBeTrue();
        api.Calls.ShouldBeEmpty();
    }
}
