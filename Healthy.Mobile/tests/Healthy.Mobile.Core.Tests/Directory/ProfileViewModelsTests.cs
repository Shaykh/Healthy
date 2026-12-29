using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

public class ProfileViewModelsTests
{
    private static readonly Guid ProfessionalId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly FakeDirectoryApi _api = new();
    private readonly FakeActions _actions = new();
    private readonly FakeTokens _tokens = new();
    private readonly FakeDataSaving _dataSaving = new();
    private readonly DirectoryOptions _options = new() { PatientWebBaseUrl = "https://patient.test" };

    private static SiteModel Site(GeoPosition? position, string? landmark = "Pres du marche") =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Clinique Soleil", "Cabinet", "Yopougon", "Sideci", "Rue 12", landmark, position);

    private ProfessionalViewModel Create() => new(_api, _actions, _tokens, _dataSaving, _options);

    private void WithProfile(params SiteModel[] sites) => _api.Professional = ApiResult<ProfessionalProfileModel>.Success(
        new ProfessionalProfileModel(ProfessionalId, "Dr Kouassi", "Medecin", "female", null, true, 15000, ["PED"], [], sites, []));

    [Fact]
    public async Task Given_APublishedProfile_When_Loading_Then_TheProfileAndSitesAreExposed()
    {
        WithProfile(Site(new GeoPosition(5.3, -4.0)));
        var vm = Create();

        await vm.LoadAsync(ProfessionalId);

        vm.Profile!.DisplayName.ShouldBe("Dr Kouassi");
        vm.Sites.Count.ShouldBe(1);
        vm.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AnUnpublishedProfile_When_Loading_Then_AnErrorIsShown()
    {
        _api.Professional = ApiResult<ProfessionalProfileModel>.Failure(FakeDirectoryApi.Problem("directory.not_found", 404));
        var vm = Create();

        await vm.LoadAsync(ProfessionalId);

        vm.Profile.ShouldBeNull();
        vm.HasError.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ASiteWithAPosition_When_OpeningTheRoute_Then_TheMapsApplicationIsOpenedOnIt()
    {
        var site = Site(new GeoPosition(5.3, -4.0));
        WithProfile(site);
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);

        await vm.OpenRouteAsync(site);

        _actions.Maps.Single().Position.ShouldBe(new GeoPosition(5.3, -4.0));
        _actions.Maps.Single().Label.ShouldContain("Clinique Soleil");
        _actions.Copied.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ASiteWithoutPosition_When_OpeningTheRoute_Then_AddressAndLandmarkAreCopied()
    {
        var site = Site(null);
        WithProfile(site);
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);

        await vm.OpenRouteAsync(site);

        _actions.Maps.ShouldBeEmpty();
        _actions.Copied.Single().ShouldBe("Rue 12, Sideci, Yopougon - Pres du marche");
        vm.SuccessKey.ShouldBe("route.address_copied");
    }

    [Fact]
    public async Task Given_AProfile_When_Sharing_Then_ThePublicLinkOfTheWebPatientIsShared()
    {
        WithProfile(Site(null));
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);

        await vm.ShareAsync();

        var shared = _actions.Shared.Single();
        shared.Url.ShouldBe($"https://patient.test/directory/professionals/{ProfessionalId}");
        shared.Title.ShouldBe("Dr Kouassi");
    }

    [Fact]
    public async Task Given_NormalModeAndALocatedSite_When_Loading_Then_TheMapIsAllowedOnThatSite()
    {
        WithProfile(Site(new GeoPosition(5.3, -4.0)));
        var vm = Create();

        await vm.LoadAsync(ProfessionalId);

        vm.MapAllowed.ShouldBeTrue();
        vm.MapPosition.ShouldBe(new GeoPosition(5.3, -4.0));
    }

    [Fact]
    public async Task Given_ReducedData_When_Loading_Then_NoMapIsAllowed()
    {
        _dataSaving.ReducedData = true;
        WithProfile(Site(new GeoPosition(5.3, -4.0)));
        var vm = Create();

        await vm.LoadAsync(ProfessionalId);

        vm.MapAllowed.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoSession_When_TogglingTheFavorite_Then_SignInIsRequiredWithoutAnyCall()
    {
        _tokens.AccessToken = null;
        WithProfile(Site(null));
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);

        await vm.ToggleFavoriteAsync();

        vm.SignInRequired.ShouldBeTrue();
        _api.Added.ShouldBeEmpty();
        _api.FavoritesCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ASession_When_TogglingTheFavoriteTwice_Then_ItIsAddedThenRemoved()
    {
        WithProfile(Site(null));
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);
        vm.IsFavorite.ShouldBeFalse();

        await vm.ToggleFavoriteAsync();
        vm.IsFavorite.ShouldBeTrue();
        _api.Added.Single().ShouldBe((DirectoryKinds.Professional, ProfessionalId));

        await vm.ToggleFavoriteAsync();
        vm.IsFavorite.ShouldBeFalse();
        _api.Removed.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_AlreadyAFavorite_When_Loading_Then_TheFavoriteStateIsKnown()
    {
        var favoriteId = Guid.NewGuid();
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([new FavoriteModel(favoriteId, DirectoryKinds.Professional, ProfessionalId, "Dr Kouassi", true)]);
        WithProfile(Site(null));
        var vm = Create();

        await vm.LoadAsync(ProfessionalId);
        vm.IsFavorite.ShouldBeTrue();

        await vm.ToggleFavoriteAsync();
        _api.Removed.ShouldBe([favoriteId]);
    }

    [Fact]
    public async Task Given_TheLimitIsReached_When_AddingTheFavorite_Then_TheErrorIsShownAndItIsNotAFavorite()
    {
        _api.AddHandler = (_, _) => ApiResult<FavoriteModel>.Failure(FakeDirectoryApi.Problem("patient.favorite_limit_reached", 409));
        WithProfile(Site(null));
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);

        await vm.ToggleFavoriteAsync();

        vm.IsFavorite.ShouldBeFalse();
        vm.HasError.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AnEstablishmentProfile_When_SharingAndAdding_Then_TheEstablishmentKindIsUsed()
    {
        var id = Guid.NewGuid();
        var vm = new EstablishmentViewModel(_api, _actions, _tokens, _dataSaving, _options);
        await vm.LoadAsync(id);

        await vm.ShareAsync();
        await vm.ToggleFavoriteAsync();

        _actions.Shared.Single().Url.ShouldBe($"https://patient.test/directory/establishments/{id}");
        _api.Added.Single().ShouldBe((DirectoryKinds.Establishment, id));
        vm.Profile!.Name.ShouldBe("Clinique Soleil");
    }

    /// <summary>ANO-17-011 : au retour sur la fiche, seul le favori est relu ; ni la fiche ni les lieux ne sont redessinés.</summary>
    [Fact]
    public async Task Given_ALoadedProfile_When_ComingBack_Then_OnlyTheFavoriteIsReadAgain()
    {
        WithProfile(Site(new GeoPosition(5.3, -4.0)));
        _tokens.AccessToken = "t";
        _api.Favorites = ApiResult<IReadOnlyList<FavoriteModel>>.Success([new FavoriteModel(Guid.NewGuid(), DirectoryKinds.Professional, ProfessionalId, "Dr Kouassi", true)]);
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);
        var changed = new List<string?>();
        var sites = 0;
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.Sites.CollectionChanged += (_, _) => sites++;

        await vm.RefreshAsync();

        vm.IsFavorite.ShouldBeTrue();
        _api.FavoritesCalls.ShouldBe(2);
        sites.ShouldBe(0);
        changed.ShouldBe([nameof(vm.MapAllowed)], "the favorite button must not blink");
    }

    [Fact]
    public async Task Given_TheSignInAsked_When_ComingBackSignedIn_Then_TheInvitationIsRemoved()
    {
        WithProfile(Site(null));
        _tokens.AccessToken = null;
        var vm = Create();
        await vm.LoadAsync(ProfessionalId);
        await vm.ToggleFavoriteAsync();
        await vm.RefreshAsync();
        vm.SignInRequired.ShouldBeTrue("still signed out");
        _tokens.AccessToken = "t";

        await vm.RefreshAsync();

        vm.SignInRequired.ShouldBeFalse();
    }
}
