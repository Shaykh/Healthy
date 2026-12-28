using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Establishments;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Agenda;

/// <summary>La copie locale de l'agenda de Seneya Pro suit la session.</summary>
public class AgendaSessionCleanupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 30, 0, TimeSpan.Zero);
    private static readonly Guid Clinic = ActiveEstablishmentTests.Clinic;
    private static readonly Guid Office = ActiveEstablishmentTests.Office;

    private sealed class MemoryStore : IKeyValueStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Get(string key) => Values.GetValueOrDefault(key);

        public void Set(string key, string value) => Values[key] = value;

        public void Remove(string key) => Values.Remove(key);
    }

    private sealed class GatedAgendaApi : IAgendaApi
    {
        public TaskCompletionSource? Gate { get; set; }

        public bool Offline { get; set; }

        public Task<ApiResult<IReadOnlyList<AgendaPractitionerModel>>> ListPractitionersAsync(Guid? professionalId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Success([]));

        public async Task<ApiResult<IReadOnlyList<AgendaItem>>> GetAgendaAsync(Guid? professionalId, DateTimeOffset from, DateTimeOffset to, Guid? siteId = null, CancellationToken cancellationToken = default)
        {
            var offline = Offline;
            if (Gate is { } gate)
            {
                await gate.Task;
            }

            return offline
                ? ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = 502, Code = "common.bad_gateway" })
                : ApiResult<IReadOnlyList<AgendaItem>>.Success(
                    [new AgendaItem(AgendaItemKind.Appointment, Now, Now.AddMinutes(30), Guid.NewGuid(), true, "confirmed", null) { Code = "RDV-7" }]);
        }
    }

    private readonly MemoryStore _store = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly GatedAgendaApi _api = new();
    private readonly StoredAgendaCache _cache;
    private readonly SessionService _session;
    private readonly ActiveEstablishmentService _establishment;

    public AgendaSessionCleanupTests()
    {
        _cache = new StoredAgendaCache(_store);
        _session = new SessionService(new FakeAuthenticationService(), _tokens, new FakeDeviceUnlock(), new FixedTimeProvider(Now), SessionPolicy.ProfessionalMaxAge);
        AgendaSessionCleanup.Attach(_session, () => _cache);
        var claims = new ActiveEstablishmentTests.Tokens
        {
            AccessToken = ActiveEstablishmentTests.TokenFor((Clinic, ["practitioner"]), (Office, ["practitioner"])),
        };
        _establishment = new ActiveEstablishmentService(claims, new ActiveEstablishmentTests.MemoryStore { Value = Clinic });
        _store.Set("healthy.language", "fr");
    }

    private AgendaViewModel Screen(IAgendaCache? cache = null) => new(_api, _establishment, cache ?? _cache, new FixedTimeProvider(Now));

    private void ShouldOnlyKeepTheSettings() => _store.Values.Keys.ShouldBe(["healthy.language"]);

    [Fact]
    public async Task Given_AnAgendaBeingRead_When_SignedOutBeforeTheAnswer_Then_NoCopyRemains()
    {
        await _session.SignInAsync();
        _api.Gate = new TaskCompletionSource();

        var load = Screen().RefreshAsync();
        await _session.SignOutAsync();
        _api.Gate.SetResult();
        await load;

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_AnAgendaBeingRead_When_AnotherPersonSignsInBeforeTheAnswer_Then_NoCopyRemains()
    {
        await _session.SignInAsync();
        _api.Gate = new TaskCompletionSource();

        var load = Screen().RefreshAsync();
        await _session.SignOutAsync();
        await _session.SignInAsync();
        _api.Gate.SetResult();
        await load;

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_ACopy_When_ANewSignInSucceeds_Then_ItIsRemoved()
    {
        await Screen().RefreshAsync();
        _cache.Load(Clinic).ShouldNotBeNull();

        await _session.SignInAsync();

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_ASessionOfTwelveHours_When_Deciding_Then_TheCopyIsRemoved()
    {
        await Screen().RefreshAsync();
        _tokens.Session = new StoredSession("refresh", Now - SessionPolicy.ProfessionalMaxAge);

        await _session.DecideAsync();

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_ANewSignIn_When_ReadingTheAgenda_Then_TheCopyIsWrittenAndReadBackOffline()
    {
        await _session.SignInAsync();
        await _session.SignOutAsync();
        await _session.SignInAsync();
        var model = Screen();
        await model.RefreshAsync();
        _api.Offline = true;

        await model.RefreshAsync();

        model.IsFromCache.ShouldBeTrue();
        model.Days.Single().Items.ShouldHaveSingleItem().Code.ShouldBe("RDV-7");
    }

    [Fact]
    public async Task Given_AStoredSession_When_RestoredAtLaunch_Then_TheCopyIsKeptAndReadBack()
    {
        await _session.SignInAsync();
        await Screen().RefreshAsync();
        // Redémarrage : nouveaux service de session et cache sur les mêmes stockages.
        var cache = new StoredAgendaCache(_store);
        var session = new SessionService(new FakeAuthenticationService(), _tokens, new FakeDeviceUnlock(), new FixedTimeProvider(Now), SessionPolicy.ProfessionalMaxAge);
        AgendaSessionCleanup.Attach(session, () => cache);

        (await session.DecideAsync()).ShouldBe(StartupDecision.Unlock);
        (await session.UnlockAsync()).ShouldBe(UnlockResult.Unlocked);
        _api.Offline = true;
        var model = Screen(cache);
        await model.RefreshAsync();

        model.IsFromCache.ShouldBeTrue();
        model.Days.Single().Items.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Given_AnotherActiveEstablishment_When_ReadingTheAgenda_Then_ItsCopyIsWrittenAndReadBack()
    {
        await _session.SignInAsync();
        var model = Screen();
        await model.RefreshAsync();
        _establishment.Select(Office).ShouldBeTrue();
        await model.RefreshAsync();
        _api.Offline = true;

        await model.RefreshAsync();

        model.IsFromCache.ShouldBeTrue();
        _cache.Load(Office).ShouldNotBeNull();
        _cache.Load(Clinic).ShouldNotBeNull();
    }
}
