using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

public class FavoritesViewModelTests
{
    private readonly FakeDirectoryApi _api = new();
    private readonly FakeDirectoryCache _cache = new();
    private readonly FakeTokens _tokens = new();

    private FavoritesViewModel Create() => new(_api, _cache, _tokens);

    private static FavoriteModel Fav(string name, bool available = true) => new(Guid.NewGuid(), DirectoryKinds.Professional, Guid.NewGuid(), name, available);

    [Fact]
    public async Task Given_Favorites_When_Loading_Then_TheyAreListedAndCached()
    {
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([Fav("Dr A"), Fav("Dr B")]);
        var vm = Create();

        await vm.LoadAsync();

        vm.Items.Select(i => i.Favorite.DisplayName).ShouldBe(["Dr A", "Dr B"]);
        _cache.Favorites.ShouldNotBeNull();
        _cache.Favorites!.Items.Count.ShouldBe(2);
        vm.IsOffline.ShouldBeFalse();
        vm.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AnUnavailableFavorite_When_Loading_Then_ItIsMarkedUnavailable()
    {
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([Fav("Dr A", available: false), Fav("Dr B")]);
        var vm = Create();

        await vm.LoadAsync();

        vm.Items[0].StatusKey.ShouldBe("favorites.unavailable");
        vm.Items[1].StatusKey.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Given_NoFavorite_When_Loading_Then_TheListIsEmptyAndFlagged()
    {
        var vm = Create();

        await vm.LoadAsync();

        vm.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NoSession_When_Loading_Then_SignInIsAskedWithoutAnyCall()
    {
        _tokens.AccessToken = null;
        var vm = Create();

        await vm.LoadAsync();

        vm.IsSignedOut.ShouldBeTrue();
        _api.FavoritesCalls.ShouldBe(0);
        _cache.FavoritesCleared.ShouldBeTrue("the cached favorites of a previous session must not outlive it");
        vm.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoConnectionAndACache_When_Loading_Then_CachedFavoritesAreShownOffline()
    {
        var saved = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        _cache.Favorites = new CachedFavorites([Fav("Dr Cache")], saved);
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Failure(FakeDirectoryApi.Problem("gateway.upstream_unavailable", 502));
        var vm = Create();

        await vm.LoadAsync();

        vm.IsOffline.ShouldBeTrue();
        vm.CachedAt.ShouldBe(saved);
        vm.Items.Select(i => i.Favorite.DisplayName).ShouldBe(["Dr Cache"]);
        vm.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ABusinessError_When_Loading_Then_TheErrorIsShownNotTheCache()
    {
        _cache.Favorites = new CachedFavorites([Fav("Dr Cache")], DateTimeOffset.UtcNow);
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Failure(FakeDirectoryApi.Problem("auth.forbidden", 403));
        var vm = Create();

        await vm.LoadAsync();

        vm.ErrorKey.ShouldBe("errors.auth.forbidden");
        vm.Items.ShouldBeEmpty();
        vm.IsOffline.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AFavorite_When_Removing_Then_ItLeavesTheListAndTheCache()
    {
        var a = Fav("Dr A");
        var b = Fav("Dr B");
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([a, b]);
        var vm = Create();
        await vm.LoadAsync();

        await vm.RemoveAsync(vm.Items[0]);

        _api.Removed.ShouldBe([a.Id]);
        vm.Items.Select(i => i.Favorite.Id).ShouldBe([b.Id]);
        _cache.Favorites!.Items.Select(i => i.Id).ShouldBe([b.Id]);
        vm.SuccessKey.ShouldBe("favorites.removed");
    }

    [Fact]
    public async Task Given_ARemovalRefused_When_Removing_Then_TheItemStaysAndTheErrorIsShown()
    {
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([Fav("Dr A")]);
        _api.RemoveResult = ApiResult.Failure(FakeDirectoryApi.Problem("patient.favorite_not_found", 404));
        var vm = Create();
        await vm.LoadAsync();

        await vm.RemoveAsync(vm.Items[0]);

        vm.Items.Count.ShouldBe(1);
        vm.HasError.ShouldBeTrue();
    }
}
