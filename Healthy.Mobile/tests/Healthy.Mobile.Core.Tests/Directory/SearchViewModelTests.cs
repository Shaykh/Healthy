using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

public class SearchViewModelTests
{
    private readonly FakeDirectoryApi _api = new();
    private readonly FakeDirectoryCache _cache = new();
    private readonly FakeDataSaving _dataSaving = new();
    private readonly FakeLocation _location = new();

    private SearchViewModel Create() => new(_api, _cache, _dataSaving, _location);

    [Fact]
    public async Task Given_NormalMode_When_Searching_Then_AllFieldsAreRequested()
    {
        var vm = Create();
        vm.Query = "pediatre";

        await vm.SearchAsync();

        _api.Searches.Single().Query.ShouldBe("pediatre");
        _api.Searches.Single().Fields.ShouldBeNull();
        vm.Items.Count.ShouldBe(1);
        vm.HasSearched.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ReducedData_When_Searching_Then_OnlyTheReducedFieldsAreRequested()
    {
        _dataSaving.ReducedData = true;
        var vm = Create();

        await vm.SearchAsync();

        var fields = _api.Searches.Single().Fields;
        fields.ShouldBe(SearchViewModel.ReducedFields);
        fields!.Split(',').ShouldContain("displayName");
        fields.Split(',').ShouldNotContain("landmark");
        fields.Split(',').ShouldNotContain("modes");
    }

    [Fact]
    public void Given_ReducedData_When_TogglingTheMap_Then_TheMapStaysOffAndNoTileIsAllowed()
    {
        _dataSaving.ReducedData = true;
        var vm = Create();

        vm.ToggleMap();

        vm.MapAllowed.ShouldBeFalse();
        vm.IsMapView.ShouldBeFalse();
        vm.ReducedData.ShouldBeTrue();
    }

    [Fact]
    public void Given_NormalMode_When_TogglingTheMapTwice_Then_ItSwitchesToTheMapAndBack()
    {
        var vm = Create();

        vm.MapAllowed.ShouldBeTrue();
        vm.ToggleMap();
        vm.IsMapView.ShouldBeTrue();
        vm.ToggleMap();
        vm.IsMapView.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TheMapIsShown_When_ReducedDataIsTurnedOn_Then_TheMapIsClosed()
    {
        var vm = Create();
        vm.ToggleMap();

        _dataSaving.ReducedData = true;
        vm.RefreshDataSaving();

        vm.IsMapView.ShouldBeFalse();
        vm.MapAllowed.ShouldBeFalse();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Given_ASuccessfulSearch_When_Done_Then_TheFirstPageIsCached()
    {
        var vm = Create();

        await vm.SearchAsync();

        _cache.Search.ShouldNotBeNull();
        _cache.Search!.Items.Select(i => i.DisplayName).ShouldBe(["Dr Kouassi"]);
        _cache.Search.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Given_NoConnectionAndACache_When_Searching_Then_CachedResultsAreShownOffline()
    {
        var saved = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        _cache.Search = new CachedSearch([FakeDirectoryApi.Entry("Dr Cache")], 1, saved);
        _api.SearchHandler = _ => ApiResult<DirectorySearchPage>.Failure(FakeDirectoryApi.Problem("gateway.upstream_unavailable", 502));
        var vm = Create();

        await vm.SearchAsync();

        vm.IsOffline.ShouldBeTrue();
        vm.CachedAt.ShouldBe(saved);
        vm.Items.Select(i => i.DisplayName).ShouldBe(["Dr Cache"]);
        vm.HasError.ShouldBeFalse();
        vm.MapAllowed.ShouldBeFalse("hors connexion, seule la liste en cache est affichée");
    }

    [Fact]
    public async Task Given_NoConnectionAndNoCache_When_Searching_Then_TheErrorIsShown()
    {
        _api.SearchHandler = _ => ApiResult<DirectorySearchPage>.Failure(FakeDirectoryApi.Problem("gateway.upstream_unavailable", 502));
        var vm = Create();

        await vm.SearchAsync();

        vm.IsOffline.ShouldBeFalse();
        vm.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
        vm.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ABusinessError_When_Searching_Then_TheCacheIsNotUsedAndTheErrorIsShown()
    {
        _cache.Search = new CachedSearch([FakeDirectoryApi.Entry("Dr Cache")], 1, DateTimeOffset.UtcNow);
        _api.SearchHandler = _ => ApiResult<DirectorySearchPage>.Failure(FakeDirectoryApi.Problem("directory.invalid_search"));
        var vm = Create();

        await vm.SearchAsync();

        vm.IsOffline.ShouldBeFalse();
        vm.HasError.ShouldBeTrue();
        vm.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_LocationGranted_When_UsingMyLocation_Then_TheSearchCarriesThePositionAndTheDefaultRadius()
    {
        var vm = Create();

        await vm.UseMyLocationAsync();

        var criteria = _api.Searches.Single();
        criteria.Position.ShouldBe(new GeoPosition(5.3364, -4.0267));
        criteria.RadiusKm.ShouldBe(5);
        vm.UserPosition.ShouldNotBeNull();
        vm.NeedsCommuneChoice.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_LocationRefused_When_UsingMyLocation_Then_TheCommuneIsAskedAndNoSearchIsMade()
    {
        _location.Position = null;
        var vm = Create();

        await vm.UseMyLocationAsync();

        vm.NeedsCommuneChoice.ShouldBeTrue();
        _api.Searches.ShouldBeEmpty();
        vm.UserPosition.ShouldBeNull();
    }

    [Fact]
    public async Task Given_TheCommuneIsAsked_When_ChoosingOne_Then_TheSearchIsByCommuneWithoutPosition()
    {
        _location.Position = null;
        var vm = Create();
        await vm.UseMyLocationAsync();

        await vm.ChooseCommuneAsync("YOP");

        vm.NeedsCommuneChoice.ShouldBeFalse();
        var criteria = _api.Searches.Single();
        criteria.Commune.ShouldBe("YOP");
        criteria.Position.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoResult_When_Widening_Then_TheRadiusIsDoubledUpToFiftyThenTheCommuneIsDropped()
    {
        _api.SearchHandler = c => ApiResult<DirectorySearchPage>.Success(new DirectorySearchPage([], 0, 1, SearchCriteria.DefaultPageSize));
        var vm = Create();
        await vm.UseMyLocationAsync();
        vm.HasNoResults.ShouldBeTrue();

        await vm.WidenSearchAsync();
        vm.RadiusKm.ShouldBe(10);
        _api.Searches.Last().RadiusKm.ShouldBe(10);

        vm.RadiusKm = 40;
        await vm.WidenSearchAsync();
        vm.RadiusKm.ShouldBe(50);

        vm.CommuneCode = "YOP";
        await vm.WidenSearchAsync();
        vm.CommuneCode.ShouldBeNull();
        vm.RadiusKm.ShouldBe(50);
    }

    [Fact]
    public async Task Given_MoreResults_When_LoadingMore_Then_TheNextPageIsAppended()
    {
        _api.SearchHandler = c => ApiResult<DirectorySearchPage>.Success(
            new DirectorySearchPage([FakeDirectoryApi.Entry($"Dr {c.Page}")], 40, c.Page, SearchCriteria.DefaultPageSize));
        var vm = Create();
        await vm.SearchAsync();
        vm.HasMore.ShouldBeTrue();

        await vm.LoadMoreAsync();

        _api.Searches.Last().Page.ShouldBe(2);
        vm.Items.Select(i => i.DisplayName).ShouldBe(["Dr 1", "Dr 2"]);
        vm.HasMore.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ResultsWithAndWithoutPosition_When_ReadingTheMarkers_Then_OnlyLocatedOnesAndTheUserAreListed()
    {
        _api.SearchHandler = c => ApiResult<DirectorySearchPage>.Success(new DirectorySearchPage(
            [FakeDirectoryApi.Entry("Dr A", new GeoPosition(5.3, -4.0)), FakeDirectoryApi.Entry("Dr B")], 2, 1, SearchCriteria.DefaultPageSize));
        var vm = Create();
        await vm.UseMyLocationAsync();

        vm.Markers.Count(m => !m.IsUser).ShouldBe(1);
        vm.Markers.Single(m => !m.IsUser).Title.ShouldBe("Dr A");
        vm.Markers.Count(m => m.IsUser).ShouldBe(1);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    public async Task Given_AnInvalidMaximumFee_When_Searching_Then_NoCallAndAnErrorIsShown(string fee)
    {
        var vm = Create();
        vm.MaxFeeText = fee;

        await vm.SearchAsync();

        _api.Searches.ShouldBeEmpty();
        vm.ErrorKey.ShouldBe("search.invalid_fee");
    }

    [Fact]
    public async Task Given_FiltersAreSet_When_Searching_Then_TheyAreSentTogether()
    {
        var vm = Create();
        vm.SpecialtyCode = "PED";
        vm.AcceptsCmu = true;
        vm.MaxFeeText = "10000";
        vm.Mode = "in_person";
        vm.Gender = "female";
        vm.Sort = "fee";

        await vm.SearchAsync();

        var criteria = _api.Searches.Single();
        criteria.Specialty.ShouldBe("PED");
        criteria.AcceptsCmu.ShouldBeTrue();
        criteria.MaxFeeXof.ShouldBe(10000);
        criteria.Mode.ShouldBe("in_person");
        criteria.Gender.ShouldBe("female");
        criteria.Sort.ShouldBe("fee");
    }

    [Fact]
    public async Task Given_TheAnyOptionOfThePickers_When_Searching_Then_NoModeNorGenderFilterIsSent()
    {
        var vm = Create();
        vm.Mode = "any";
        vm.Gender = "any";

        await vm.SearchAsync();

        _api.Searches.Single().Mode.ShouldBeNull();
        _api.Searches.Single().Gender.ShouldBeNull();
        SearchViewModel.ModeOptions.ShouldBe(["any", "in_person", "teleconsultation", "home_visit"]);
        SearchViewModel.GenderOptions.ShouldBe(["any", "female", "male"]);
        SearchViewModel.SortOptions.ShouldBe(["availability", "distance", "fee"]);
    }

    [Fact]
    public async Task Given_TheReferentials_When_Initializing_Then_CommunesAndSpecialtiesAreLoaded()
    {
        var vm = Create();

        await vm.InitializeAsync();

        _api.ReferentialKinds.ShouldBe(["specialties", "communes"], ignoreOrder: true);
        vm.Communes.Count.ShouldBe(1);
        vm.Specialties.Count.ShouldBe(1);
    }
}
