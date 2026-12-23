using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Establishments;

/// <summary>Choix de l'établissement actif de Seneya Pro : noms lus à la fiche publique, repli sur un libellé court, choix mémorisé.</summary>
public class EstablishmentChoiceViewModelTests
{
    private static (EstablishmentChoiceViewModel Model, ActiveEstablishmentService Service, ActiveEstablishmentTests.MemoryStore Store) Create(Func<Guid, ApiResult<EstablishmentProfileModel>> profile) =>
        Create(id => Task.FromResult(profile(id)));

    private static (EstablishmentChoiceViewModel Model, ActiveEstablishmentService Service, ActiveEstablishmentTests.MemoryStore Store) Create(Func<Guid, Task<ApiResult<EstablishmentProfileModel>>> profile)
    {
        var tokens = new ActiveEstablishmentTests.Tokens
        {
            AccessToken = ActiveEstablishmentTests.TokenFor((ActiveEstablishmentTests.Clinic, ["practitioner"]), (ActiveEstablishmentTests.Office, ["secretary"])),
        };
        var store = new ActiveEstablishmentTests.MemoryStore();
        var service = new ActiveEstablishmentService(tokens, store);
        var directory = new ProfileByIdDirectory(profile);
        return (new EstablishmentChoiceViewModel(service, directory), service, store);
    }

    private sealed class ProfileByIdDirectory : IDirectoryApi
    {
        private readonly Func<Guid, Task<ApiResult<EstablishmentProfileModel>>> _profile;
        private readonly FakeDirectoryApi _inner = new();

        public ProfileByIdDirectory(Func<Guid, Task<ApiResult<EstablishmentProfileModel>>> profile) => _profile = profile;

        public Task<ApiResult<EstablishmentProfileModel>> GetEstablishmentAsync(Guid id, CancellationToken cancellationToken = default) => _profile(id);

        public Task<ApiResult<DirectorySearchPage>> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken = default) => _inner.SearchAsync(criteria, cancellationToken);

        public Task<ApiResult<ProfessionalProfileModel>> GetProfessionalAsync(Guid id, CancellationToken cancellationToken = default) => _inner.GetProfessionalAsync(id, cancellationToken);

        public Task<ApiResult<IReadOnlyList<ReferentialEntry>>> ListReferentialAsync(string kind, CancellationToken cancellationToken = default) => _inner.ListReferentialAsync(kind, cancellationToken);

        public Task<ApiResult<IReadOnlyList<FavoriteModel>>> ListFavoritesAsync(CancellationToken cancellationToken = default) => _inner.ListFavoritesAsync(cancellationToken);

        public Task<ApiResult<FavoriteModel>> AddFavoriteAsync(string targetKind, Guid targetId, CancellationToken cancellationToken = default) => _inner.AddFavoriteAsync(targetKind, targetId, cancellationToken);

        public Task<ApiResult> RemoveFavoriteAsync(Guid favoriteId, CancellationToken cancellationToken = default) => _inner.RemoveFavoriteAsync(favoriteId, cancellationToken);

        public Task<ApiResult<CoverageCatalogModel>> GetCoverageCatalogAsync(CancellationToken cancellationToken = default) => _inner.GetCoverageCatalogAsync(cancellationToken);
    }

    private static ApiResult<EstablishmentProfileModel> Named(Guid id, string name) =>
        ApiResult<EstablishmentProfileModel>.Success(new EstablishmentProfileModel(id, name, "clinic", true, true, [], [], [], []));

    [Fact]
    public async Task Given_TwoMemberships_When_Loading_Then_NamesComeFromThePublicProfileWithAShortFallback()
    {
        var (model, _, _) = Create(id => id == ActiveEstablishmentTests.Clinic
            ? Named(id, "Clinique Soleil")
            : ApiResult<EstablishmentProfileModel>.Failure(new ApiProblem { Status = 404, Code = "directory.not_found" }));

        await model.LoadAsync();

        model.Choices.Count.ShouldBe(2);
        model.Choices[0].Name.ShouldBe("Clinique Soleil");
        model.Choices[1].Name.ShouldBe("bbbbbbbb");
        model.NeedsChoice.ShouldBeTrue();
    }

    /// <summary>
    /// ANO-15-012 : au déverrouillage, la page et le changement d'état de la session chargent les établissements en même temps ; les deux chargements
    /// ne doivent pas cumuler leurs résultats (l'unique établissement apparaissait deux fois et un choix était proposé).
    /// </summary>
    [Fact]
    public async Task Given_TwoOverlappingLoads_When_BothComplete_Then_EachEstablishmentIsListedOnce()
    {
        var gate = new TaskCompletionSource();
        var (model, _, _) = Create(async id =>
        {
            await gate.Task;
            return Named(id, id == ActiveEstablishmentTests.Clinic ? "Clinique Soleil" : "Cabinet Lune");
        });

        var first = model.LoadAsync();
        var second = model.LoadAsync();
        gate.SetResult();
        await Task.WhenAll(first, second);

        model.Choices.Select(c => c.Name).ShouldBe(["Clinique Soleil", "Cabinet Lune"]);
    }

    [Fact]
    public async Task Given_AChoice_When_Selecting_Then_ItIsActiveAndNoMoreChoiceIsNeeded()
    {
        var (model, service, store) = Create(id => Named(id, "X"));
        await model.LoadAsync();

        model.Select(ActiveEstablishmentTests.Office);

        service.CurrentId.ShouldBe(ActiveEstablishmentTests.Office);
        store.Value.ShouldBe(ActiveEstablishmentTests.Office);
        model.NeedsChoice.ShouldBeFalse();
        model.CurrentName.ShouldBe("X");
    }

    [Fact]
    public async Task Given_NoMembership_When_Loading_Then_TheEmptyStateIsShown()
    {
        var service = new ActiveEstablishmentService(new ActiveEstablishmentTests.Tokens { AccessToken = null }, new ActiveEstablishmentTests.MemoryStore());
        var model = new EstablishmentChoiceViewModel(service, new FakeDirectoryApi());

        await model.LoadAsync();

        model.HasNoEstablishment.ShouldBeTrue();
        model.Choices.ShouldBeEmpty();
    }
}
