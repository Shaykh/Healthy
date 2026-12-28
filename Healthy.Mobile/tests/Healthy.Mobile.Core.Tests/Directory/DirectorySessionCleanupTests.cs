using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>La copie locale de l'annuaire (dernière recherche, favoris) suit la session.</summary>
public class DirectorySessionCleanupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private sealed class MemoryStore : IKeyValueStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Get(string key) => Values.GetValueOrDefault(key);

        public void Set(string key, string value) => Values[key] = value;

        public void Remove(string key) => Values.Remove(key);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly MemoryStore _store = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly StoredDirectoryCache _cache;
    private readonly SessionService _session;

    public DirectorySessionCleanupTests()
    {
        _cache = new StoredDirectoryCache(_store);
        _session = new SessionService(new FakeAuthenticationService(), _tokens, new FakeDeviceUnlock(), new Clock());
        DirectorySessionCleanup.Attach(_session, () => _cache);
    }

    private void Fill()
    {
        _cache.SaveSearch(new CachedSearch([FakeDirectoryApi.Entry("Dr Kouassi")], 1, Now));
        _cache.SaveFavorites(new CachedFavorites([], Now));
        _store.Set("healthy.language", "fr");
    }

    private void ShouldOnlyKeepTheSettings() => _store.Values.Keys.ShouldBe(["healthy.language"]);

    [Fact]
    public async Task Given_ACopy_When_SignedOut_Then_SearchAndFavoritesAreRemovedAndSettingsStay()
    {
        await _session.SignInAsync();
        Fill();

        await _session.SignOutAsync();

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_ACopy_When_ANewSignInSucceeds_Then_ItIsRemoved()
    {
        Fill();

        await _session.SignInAsync();

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_ACopy_When_TheSessionHasExpired_Then_ItIsRemoved()
    {
        _tokens.Session = new StoredSession("refresh", Now - SessionPolicy.MaxAge);
        Fill();

        await _session.DecideAsync();

        ShouldOnlyKeepTheSettings();
    }

    [Fact]
    public async Task Given_ASearchInProgress_When_SignedOutBeforeTheAnswer_Then_NoCopyIsWrittenBack()
    {
        var api = new FakeDirectoryApi { SearchGate = new TaskCompletionSource() };
        var model = new SearchViewModel(api, _cache, new FakeDataSaving(), new FakeLocation());
        await _session.SignInAsync();

        var search = model.SearchAsync();
        await _session.SignOutAsync();
        api.SearchGate.SetResult();
        await search;

        _cache.LoadSearch().ShouldBeNull();
    }

    [Fact]
    public async Task Given_FavoritesBeingRead_When_SignedOutBeforeTheAnswer_Then_NoCopyIsWrittenBack()
    {
        var api = new FakeDirectoryApi { FavoritesGate = new TaskCompletionSource() };
        await _session.SignInAsync();
        var model = new FavoritesViewModel(api, _cache, _session);

        var load = model.LoadAsync();
        await _session.SignOutAsync();
        api.FavoritesGate.SetResult();
        await load;

        _cache.LoadFavorites().ShouldBeNull();
    }

    [Fact]
    public async Task Given_AFavoriteBeingRemoved_When_SignedOutBeforeTheAnswer_Then_NoCopyIsWrittenBack()
    {
        var api = new FakeDirectoryApi { RemoveGate = new TaskCompletionSource() };
        await _session.SignInAsync();
        var model = new FavoritesViewModel(api, _cache, _session);
        var item = new FavoriteItem(new FavoriteModel(Guid.NewGuid(), DirectoryKinds.Establishment, Guid.NewGuid(), "Clinique", true));

        var removal = model.RemoveAsync(item);
        await _session.SignOutAsync();
        api.RemoveGate.SetResult();
        await removal;

        _cache.LoadFavorites().ShouldBeNull();
    }

    [Fact]
    public async Task Given_ASignedOutVisitor_When_SearchingAgain_Then_TheNewSearchIsKept()
    {
        await _session.SignInAsync();
        await _session.SignOutAsync();
        var model = new SearchViewModel(new FakeDirectoryApi(), _cache, new FakeDataSaving(), new FakeLocation());

        await model.SearchAsync();

        _cache.LoadSearch().ShouldNotBeNull();
    }
}
