using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

public class StoredDirectoryCacheTests
{
    private sealed class MemoryStore : IKeyValueStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Get(string key) => Values.GetValueOrDefault(key);

        public void Set(string key, string value) => Values[key] = value;

        public void Remove(string key) => Values.Remove(key);
    }

    private readonly MemoryStore _store = new();

    [Fact]
    public void Given_Results_When_SavedThenLoaded_Then_TheyAreRestoredIncludingPosition()
    {
        var saved = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        var entry = FakeDirectoryApi.Entry("Dr Kouassi", new GeoPosition(5.3, -4.0));
        new StoredDirectoryCache(_store).SaveSearch(new CachedSearch([entry], 7, saved));

        var loaded = new StoredDirectoryCache(_store).LoadSearch();

        loaded.ShouldNotBeNull();
        loaded!.SavedAt.ShouldBe(saved);
        loaded.TotalCount.ShouldBe(7);
        loaded.Items.Single().DisplayName.ShouldBe("Dr Kouassi");
        loaded.Items.Single().Position.ShouldBe(new GeoPosition(5.3, -4.0));
        loaded.Items.Single().Id.ShouldBe(entry.Id);
    }

    [Fact]
    public void Given_Favorites_When_SavedThenLoaded_Then_TheyAreRestored()
    {
        var favorite = new FavoriteModel(Guid.NewGuid(), DirectoryKinds.Establishment, Guid.NewGuid(), "Clinique", false);
        new StoredDirectoryCache(_store).SaveFavorites(new CachedFavorites([favorite], DateTimeOffset.UtcNow));

        var loaded = new StoredDirectoryCache(_store).LoadFavorites();

        loaded!.Items.Single().ShouldBe(favorite);
    }

    [Fact]
    public void Given_NothingSaved_When_Loading_Then_NullIsReturned()
    {
        var cache = new StoredDirectoryCache(_store);

        cache.LoadSearch().ShouldBeNull();
        cache.LoadFavorites().ShouldBeNull();
    }

    [Fact]
    public void Given_ACorruptedValue_When_Loading_Then_NullIsReturnedWithoutException()
    {
        _store.Set(StoredDirectoryCache.SearchKey, "{not json");
        _store.Set(StoredDirectoryCache.FavoritesKey, "[]");

        var cache = new StoredDirectoryCache(_store);

        cache.LoadSearch().ShouldBeNull();
        cache.LoadFavorites().ShouldBeNull();
    }

    [Fact]
    public void Given_Favorites_When_ClearingOnlyTheFavorites_Then_TheSearchStays()
    {
        var cache = new StoredDirectoryCache(_store);
        cache.SaveSearch(new CachedSearch([FakeDirectoryApi.Entry("A")], 1, DateTimeOffset.UtcNow));
        cache.SaveFavorites(new CachedFavorites([], DateTimeOffset.UtcNow));

        cache.ClearFavorites();

        cache.LoadFavorites().ShouldBeNull();
        cache.LoadSearch().ShouldNotBeNull();
    }

    [Fact]
    public void Given_ACache_When_Cleared_Then_BothEntriesAreRemoved()
    {
        var cache = new StoredDirectoryCache(_store);
        cache.SaveSearch(new CachedSearch([FakeDirectoryApi.Entry("A")], 1, DateTimeOffset.UtcNow));
        cache.SaveFavorites(new CachedFavorites([], DateTimeOffset.UtcNow));

        cache.Clear();

        _store.Values.ShouldBeEmpty();
    }
}
