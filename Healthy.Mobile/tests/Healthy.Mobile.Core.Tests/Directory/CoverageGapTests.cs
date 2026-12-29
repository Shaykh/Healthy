using System.Globalization;
using System.Net;
using System.Text;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>Branches de l'annuaire non encore exercées (tests de couverture d'un code déjà correct, sans changement de comportement).</summary>
public class CoverageGapTests
{
    private readonly FakeDirectoryApi _api = new();
    private readonly FakeDirectoryCache _cache = new();
    private readonly FakeTokens _tokens = new();
    private readonly FakeActions _actions = new();
    private readonly FakeDataSaving _dataSaving = new();
    private readonly DirectoryOptions _options = new() { PatientWebBaseUrl = "https://patient.test" };

    private static FavoriteModel Fav(string name, bool available = true) => new(Guid.NewGuid(), DirectoryKinds.Professional, Guid.NewGuid(), name, available);

    private static (DirectoryApi Api, List<HttpRequestMessage> Requests) CreateApi(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var requests = new List<HttpRequestMessage>();
        var handler = new DelegatingStub(request =>
        {
            requests.Add(request);
            return respond(request);
        });
        var client = HealthyApiClientFactory.Create(new HealthyApiOptions { BaseUrl = "http://gateway.test" }, handler);
        return (new DirectoryApi(client), requests);
    }

    private sealed class DelegatingStub : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public DelegatingStub(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(_respond(request));
    }

    [Fact]
    public void Given_Models_When_ReadingComputedMembers_Then_TheyReflectTheState()
    {
        var available = new FavoriteItem(Fav("Dr A"));
        var unavailable = new FavoriteItem(Fav("Dr B", available: false));

        available.IsAvailable.ShouldBeTrue();
        unavailable.IsAvailable.ShouldBeFalse();
        available.KindKey.ShouldBe("favorites.kind.professional");
    }

    [Fact]
    public void Given_Records_When_ComparingAndPrinting_Then_ValueSemanticsApply()
    {
        var id = Guid.NewGuid();
        var site = new SiteModel(id, null, null, "Cabinet", null, null, null, null, new GeoPosition(1, 2), "lun : 8h");
        var copy = site with { Name = "Cabinet" };
        var other = site with { Name = "Autre" };
        var professional = new ProfessionalProfileModel(id, "Dr", null, null, null, true, null, [], [], [site], []);
        var establishment = new EstablishmentProfileModel(id, "Clinique", null, true, false, [], [site], [], []);

        copy.ShouldBe(site);
        copy.GetHashCode().ShouldBe(site.GetHashCode());
        other.ShouldNotBe(site);
        site.ToString().ShouldContain("Cabinet");
        (professional with { DisplayName = "Dr" }).ShouldBe(professional);
        professional.ToString().ShouldContain("Dr");
        professional.GetHashCode().ShouldBe(professional.GetHashCode());
        establishment.ToString().ShouldContain("Clinique");
        establishment.GetHashCode().ShouldBe(establishment.GetHashCode());
        (establishment with { Name = "X" }).ShouldNotBe(establishment);
        var (siteId, _, _, name, _, _, _, _, position, hours) = site;
        siteId.ShouldBe(id);
        name.ShouldBe("Cabinet");
        position.ShouldBe(new GeoPosition(1, 2));
        hours.ShouldBe("lun : 8h");
    }

    [Fact]
    public async Task Given_AnOfflineList_When_Removing_Then_ItIsRefusedWithoutCall()
    {
        _cache.Favorites = new CachedFavorites([Fav("Dr Cache")], DateTimeOffset.UtcNow);
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Failure(FakeDirectoryApi.Problem("gateway.upstream_unavailable", 502));
        var vm = new FavoritesViewModel(_api, _cache, _tokens);
        await vm.LoadAsync();

        await vm.RemoveAsync(vm.Items[0]);

        _api.Removed.ShouldBeEmpty();
        vm.ErrorKey.ShouldBe("favorites.offline_readonly");
        vm.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_AProfileNotLoaded_When_Sharing_Then_NothingIsShared()
    {
        var vm = new EstablishmentViewModel(_api, _actions, _tokens, _dataSaving, _options);

        await vm.ShareAsync();

        _actions.Shared.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnEstablishmentError_When_Loading_Then_TheProfileIsClearedAndTheErrorShown()
    {
        _api.Establishment = ApiResult<EstablishmentProfileModel>.Failure(FakeDirectoryApi.Problem("directory.not_found", 404));
        var vm = new EstablishmentViewModel(_api, _actions, _tokens, _dataSaving, _options);

        await vm.LoadAsync(Guid.NewGuid());

        vm.Profile.ShouldBeNull();
        vm.HasError.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AFavoriteTarget_When_TheRemovalFails_Then_TheFavoriteStaysAndTheErrorIsShown()
    {
        var professionalId = Guid.NewGuid();
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([new FavoriteModel(Guid.NewGuid(), DirectoryKinds.Professional, professionalId, "Dr", true)]);
        _api.RemoveResult = ApiResult.Failure(FakeDirectoryApi.Problem("patient.favorite_not_found", 404));
        var vm = new ProfessionalViewModel(_api, _actions, _tokens, _dataSaving, _options);
        await vm.LoadAsync(professionalId);
        vm.IsFavorite.ShouldBeTrue();

        await vm.ToggleFavoriteAsync();

        vm.IsFavorite.ShouldBeTrue();
        vm.HasError.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AnotherError_When_AddingAFavorite_Then_TheErrorIsShown()
    {
        _api.AddHandler = (_, _) => ApiResult<FavoriteModel>.Failure(FakeDirectoryApi.Problem("auth.forbidden", 403));
        var vm = new ProfessionalViewModel(_api, _actions, _tokens, _dataSaving, _options);
        await vm.LoadAsync(Guid.NewGuid());

        await vm.ToggleFavoriteAsync();

        vm.IsFavorite.ShouldBeFalse();
        vm.ErrorKey.ShouldBe("errors.auth.forbidden");
    }

    [Fact]
    public void Given_TheSearchScreen_When_ReadingItsMembers_Then_TheyReflectTheState()
    {
        var vm = new SearchViewModel(_api, _cache, _dataSaving, new FakeLocation());

        vm.SearchCommand.ShouldNotBeNull();
        vm.LoadMoreCommand.ShouldNotBeNull();
        vm.UseMyLocationCommand.ShouldNotBeNull();
        vm.ToggleMapCommand.ShouldNotBeNull();
        vm.WidenSearchCommand.ShouldNotBeNull();
        vm.ChooseCommuneCommand.ShouldNotBeNull();
        vm.ReducedData.ShouldBeFalse();
        vm.MapAllowed.ShouldBeTrue();
        vm.ShowMap.ShouldBeFalse();
        vm.ShowList.ShouldBeTrue();
        vm.HasNoResults.ShouldBeFalse();
    }

    [Fact]
    public void Given_TheFavoritesScreen_When_ReadingItsCommand_Then_ItIsAvailable()
    {
        new FavoritesViewModel(_api, _cache, _tokens).RemoveCommand.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("teleconsultation", "male", "availability", "mode=teleconsultation", "gender=male", "sort=availability")]
    [InlineData("home_visit", "female", "fee", "mode=home_visit", "gender=female", "sort=fee")]
    public async Task Given_OtherEnumValues_When_Searching_Then_TheyAreSent(string mode, string gender, string sort, string expectedMode, string expectedGender, string expectedSort)
    {
        var (api, requests) = CreateApi(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"items":[],"total":0,"page":1,"pageSize":20}""", Encoding.UTF8, "application/json") });

        await api.SearchAsync(new SearchCriteria { Mode = mode, Gender = gender, Sort = sort });

        var query = requests.Single().RequestUri!.Query;
        query.ShouldContain(expectedMode);
        query.ShouldContain(expectedGender);
        query.ShouldContain(expectedSort);
    }

    /// <summary>ANO-17-009 : jours traduits et rangés, listes de plages lues, valeurs illisibles (nombre, vide, booléen) ignorées.</summary>
    [Theory]
    [InlineData("fr", """{"friday":["08:00-17:00"],"monday":["08:00-12:00","14:00-17:00"],"garde":"24 h","sat":3,"sun":null,"open":true}""", "Lundi : 08:00 – 12:00, 14:00 – 17:00\nVendredi : 08:00 – 17:00\ngarde : 24 h")]
    [InlineData("en", """{"sunday":"9h-12h"}""", "Sunday : 9h-12h")]
    [InlineData("fr", """{"text":" Lun-Ven 8h-17h "}""", "Lun-Ven 8h-17h")]
    [InlineData("fr", """{"monday":[" "]}""", null)]
    public async Task Given_OpeningHours_When_ReadingAProfile_Then_OneLinePerDayInTheAppLanguage(string language, string hours, string? expected)
    {
        var body = """{"id":"44444444-4444-4444-4444-444444444444","name":"Clinique","verified":true,"acceptsCmu":false,"services":[],"acceptedPaymentMeans":[],"practitioners":[],"sites":[{"id":"22222222-2222-2222-2222-222222222222","name":"Siege","openingHours":"""
            + hours + "}]}";
        var (api, _) = CreateApi(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        try
        {
            var result = await api.GetEstablishmentAsync(Guid.NewGuid());

            result.Value!.Sites.Single().OpeningHours.ShouldBe(expected);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public async Task Given_AServerErrorWithoutProblemBody_When_Calling_Then_AGenericCodeIsReturned()
    {
        var (api, _) = CreateApi(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("boom", Encoding.UTF8, "text/plain") });

        var result = await api.GetCoverageCatalogAsync();

        result.IsSuccess.ShouldBeFalse();
        result.Problem!.Status.ShouldBe(500);
        result.Problem.Code.ShouldNotBeNullOrEmpty();
    }
}
