using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Socle des fiches publiques (praticien, établissement) : favori après connexion, itinéraire, partage (US-025 à US-027).</summary>
public abstract partial class DirectoryProfileViewModel : PatientScreenViewModel
{
    private readonly IDirectoryApi _api;
    private readonly INativeActions _actions;
    private readonly IAccessTokenSource _tokens;
    private readonly IDataSavingSettings _dataSaving;
    private readonly DirectoryOptions _options;
    private Guid? _favoriteId;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isFavorite;
    [ObservableProperty] private bool _signInRequired;

    /// <summary>Crée le socle.</summary>
    protected DirectoryProfileViewModel(IDirectoryApi api, INativeActions actions, IAccessTokenSource tokens, IDataSavingSettings dataSaving, DirectoryOptions options)
    {
        _api = api;
        _actions = actions;
        _tokens = tokens;
        _dataSaving = dataSaving;
        _options = options;
    }

    /// <summary>Sites de la fiche.</summary>
    public ObservableCollection<SiteModel> Sites { get; } = [];

    /// <summary>Vrai si la carte du premier site localisé peut s'afficher (position connue, mode « données réduites » inactif).</summary>
    public bool MapAllowed => !_dataSaving.ReducedData && MapPosition is not null;

    /// <summary>Position à montrer sur la carte de la fiche (premier site ayant une position).</summary>
    public GeoPosition? MapPosition => Sites.FirstOrDefault(s => s.Position is not null)?.Position;

    /// <summary>Nature de la cible (<see cref="DirectoryKinds"/>).</summary>
    protected abstract string TargetKind { get; }

    /// <summary>Identifiant demandé de la fiche.</summary>
    protected Guid TargetId { get; set; }

    /// <summary>Titre du partage (nom affiché), vide tant que la fiche n'est pas chargée.</summary>
    protected abstract string ShareTitle { get; }

    /// <summary>Ouvre l'application de cartes sur le site ; sans position, l'adresse et le point de repère sont copiés (US-025).</summary>
    public async Task OpenRouteAsync(SiteModel site)
    {
        ClearMessages();
        if (site.Position is not null)
        {
            await _actions.OpenMapAsync(site.Position, site.EstablishmentName ?? site.Name);
            return;
        }

        var address = string.Join(", ", new[] { site.AddressLine, site.Neighbourhood, site.Commune }.Where(part => !string.IsNullOrWhiteSpace(part)));
        var text = string.IsNullOrWhiteSpace(site.Landmark) ? address : $"{address} - {site.Landmark}";
        await _actions.CopyAsync(text);
        Succeed("route.address_copied");
    }

    /// <summary>Partage le lien de la fiche publique du web patient (WhatsApp, SMS).</summary>
    public async Task ShareAsync()
    {
        if (ShareTitle.Length == 0)
        {
            return;
        }

        await _actions.ShareAsync(ShareTitle, ShareLinks.For(_options.PatientWebBaseUrl, TargetKind, TargetId));
    }

    /// <summary>Ajoute ou retire le favori ; sans session, la connexion est demandée (le favori est proposé après connexion).</summary>
    public async Task ToggleFavoriteAsync()
    {
        ClearMessages();
        SignInRequired = false;
        if (_tokens.AccessToken is null)
        {
            SignInRequired = true;
            return;
        }

        IsBusy = true;
        try
        {
            if (IsFavorite && _favoriteId is { } existing)
            {
                var removed = await _api.RemoveFavoriteAsync(existing);
                if (!removed.IsSuccess)
                {
                    Fail(removed.Problem!);
                    return;
                }

                IsFavorite = false;
                _favoriteId = null;
                Succeed("favorites.removed");
                return;
            }

            var added = await _api.AddFavoriteAsync(TargetKind, TargetId);
            if (added.IsSuccess)
            {
                IsFavorite = true;
                _favoriteId = added.Value!.Id;
                Succeed("favorites.added");
            }
            else if (added.Problem!.Code == "patient.favorite_already_exists")
            {
                await RefreshFavoriteAsync();
            }
            else
            {
                Fail(added.Problem);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Au retour sur la fiche déjà chargée : relit seulement le favori et le droit d'afficher la carte (connexion ou mode « données réduites » changés
    /// entre-temps). Relire la fiche entière la redessinait et figeait l'écran (ANO-17-011).
    /// </summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        SignInRequired = SignInRequired && _tokens.AccessToken is null;
        OnPropertyChanged(nameof(MapAllowed));
        await RefreshFavoriteAsync(cancellationToken);
    }

    /// <summary>Remplit les sites et relit l'état du favori ; à appeler une fois la fiche reçue.</summary>
    protected async Task OnLoadedAsync(IEnumerable<SiteModel> sites, CancellationToken cancellationToken)
    {
        Sites.Clear();
        foreach (var site in sites)
        {
            Sites.Add(site);
        }

        OnPropertyChanged(nameof(MapAllowed));
        OnPropertyChanged(nameof(MapPosition));
        await RefreshFavoriteAsync(cancellationToken);
    }

    private async Task RefreshFavoriteAsync(CancellationToken cancellationToken = default)
    {
        // État posé une seule fois, après la réponse : le bouton ne clignote pas.
        var favorites = _tokens.AccessToken is null ? null : await _api.ListFavoritesAsync(cancellationToken);
        var match = favorites?.Value?.FirstOrDefault(f => f.TargetKind == TargetKind && f.TargetId == TargetId);
        _favoriteId = match?.Id;
        IsFavorite = match is not null;
    }
}

/// <summary>Fiche praticien (US-023) : badge vérifié, actes avec tarif et acompte, lieux (RG-025, RG-026).</summary>
public sealed partial class ProfessionalViewModel : DirectoryProfileViewModel
{
    private readonly IDirectoryApi _api;

    [ObservableProperty]
    private ProfessionalProfileModel? _profile;

    /// <summary>Crée l'écran.</summary>
    public ProfessionalViewModel(IDirectoryApi api, INativeActions actions, IAccessTokenSource tokens, IDataSavingSettings dataSaving, DirectoryOptions options)
        : base(api, actions, tokens, dataSaving, options)
    {
        _api = api;
    }

    /// <inheritdoc />
    protected override string TargetKind => DirectoryKinds.Professional;

    /// <inheritdoc />
    protected override string ShareTitle => Profile?.DisplayName ?? string.Empty;

    /// <summary>Charge la fiche ; <c>404</c> <c>directory.not_found</c> pour une fiche non publiée.</summary>
    public async Task LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        TargetId = id;
        ClearMessages();
        IsLoading = true;
        try
        {
            var result = await _api.GetProfessionalAsync(id, cancellationToken);
            if (!result.IsSuccess)
            {
                Profile = null;
                Fail(result.Problem!);
                return;
            }

            Profile = result.Value;
            await OnLoadedAsync(Profile!.Sites, cancellationToken);
        }
        finally
        {
            IsLoading = false;
        }
    }
}

/// <summary>Fiche établissement (US-024) : sites, horaires, point de repère, moyens de paiement, praticiens publiés.</summary>
public sealed partial class EstablishmentViewModel : DirectoryProfileViewModel
{
    private readonly IDirectoryApi _api;

    [ObservableProperty]
    private EstablishmentProfileModel? _profile;

    /// <summary>Crée l'écran.</summary>
    public EstablishmentViewModel(IDirectoryApi api, INativeActions actions, IAccessTokenSource tokens, IDataSavingSettings dataSaving, DirectoryOptions options)
        : base(api, actions, tokens, dataSaving, options)
    {
        _api = api;
    }

    /// <inheritdoc />
    protected override string TargetKind => DirectoryKinds.Establishment;

    /// <inheritdoc />
    protected override string ShareTitle => Profile?.Name ?? string.Empty;

    /// <summary>Charge la fiche ; <c>404</c> <c>directory.not_found</c> pour une fiche non publiée.</summary>
    public async Task LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        TargetId = id;
        ClearMessages();
        IsLoading = true;
        try
        {
            var result = await _api.GetEstablishmentAsync(id, cancellationToken);
            if (!result.IsSuccess)
            {
                Profile = null;
                Fail(result.Problem!);
                return;
            }

            Profile = result.Value;
            await OnLoadedAsync(Profile!.Sites, cancellationToken);
        }
        finally
        {
            IsLoading = false;
        }
    }
}
