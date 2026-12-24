using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Écran Recherche (US-020 à US-022, D10, D12) : champ unique, filtres, liste ou carte, élargissement quand rien n'est trouvé. Géolocalisation demandée à
/// l'usage (refus : choix de la commune, US-021 c1). Mode « données réduites » : champs réduits, aucune carte. Hors connexion : derniers résultats en cache.
/// </summary>
public sealed partial class SearchViewModel : PatientScreenViewModel
{
    /// <summary>Champs demandés en mode « données réduites » (RG-027) : le nécessaire à une ligne de liste (<c>id</c> et <c>kind</c> sont toujours renvoyés).</summary>
    public const string ReducedFields = "displayName,specialties,commune,distanceMeters,feeMinXof,verified,acceptsCmu,siteId";

    private const double MaxRadiusKm = 50;
    private const string AnyOption = "any";

    private readonly IDirectoryApi _api;
    private readonly IDirectoryCache _cache;
    private readonly IDataSavingSettings _dataSaving;
    private readonly ILocationProvider _location;
    private readonly TimeProvider _clock;
    private int _page = 1;

    [ObservableProperty] private string _query = string.Empty;
    [ObservableProperty] private string? _specialtyCode;
    [ObservableProperty] private string? _communeCode;
    [ObservableProperty] private bool _acceptsCmu;
    [ObservableProperty] private string _maxFeeText = string.Empty;
    [ObservableProperty] private string? _mode = AnyOption;
    [ObservableProperty] private string? _gender = AnyOption;
    [ObservableProperty] private string? _sort = "availability";
    [ObservableProperty] private double _radiusKm = SearchCriteria.DefaultRadiusKm;
    [ObservableProperty] private bool _isMapView;
    [ObservableProperty] private bool _isOffline;
    [ObservableProperty] private DateTimeOffset? _cachedAt;
    [ObservableProperty] private bool _needsCommuneChoice;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasMore;
    [ObservableProperty] private bool _hasSearched;
    [ObservableProperty] private GeoPosition? _userPosition;

    /// <summary>Crée l'écran.</summary>
    public SearchViewModel(IDirectoryApi api, IDirectoryCache cache, IDataSavingSettings dataSaving, ILocationProvider location, TimeProvider? clock = null)
    {
        _api = api;
        _cache = cache;
        _dataSaving = dataSaving;
        _location = location;
        _clock = clock ?? TimeProvider.System;
        SearchCommand = new AsyncRelayCommand(SearchAsync);
        LoadMoreCommand = new AsyncRelayCommand(LoadMoreAsync);
        UseMyLocationCommand = new AsyncRelayCommand(UseMyLocationAsync);
        ToggleMapCommand = new RelayCommand(ToggleMap);
        WidenSearchCommand = new AsyncRelayCommand(WidenSearchAsync);
        ChooseCommuneCommand = new AsyncRelayCommand<string>(ChooseCommuneAsync);
    }

    /// <summary>Modes de consultation proposés (<c>any</c> : aucun filtre).</summary>
    public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> ModeOptions = new[] { AnyOption, "in_person", "teleconsultation", "home_visit" }.AsReadOnly();

    /// <summary>Genres proposés (<c>any</c> : aucun filtre).</summary>
    public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> GenderOptions = new[] { AnyOption, "female", "male" }.AsReadOnly();

    /// <summary>Tris proposés (RG-021).</summary>
    public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> SortOptions = new[] { "availability", "distance", "fee" }.AsReadOnly();

    /// <summary>Résultats affichés.</summary>
    public ObservableCollection<DirectoryEntryModel> Items { get; } = [];

    /// <summary>Communes proposées.</summary>
    public ObservableCollection<ReferentialEntry> Communes { get; } = [];

    /// <summary>Spécialités proposées (raccourcis).</summary>
    public ObservableCollection<ReferentialEntry> Specialties { get; } = [];

    /// <summary>Lance la recherche.</summary>
    public IAsyncRelayCommand SearchCommand { get; }

    /// <summary>Charge la page suivante.</summary>
    public IAsyncRelayCommand LoadMoreCommand { get; }

    /// <summary>Recherche autour de la patiente.</summary>
    public IAsyncRelayCommand UseMyLocationCommand { get; }

    /// <summary>Bascule liste et carte.</summary>
    public IRelayCommand ToggleMapCommand { get; }

    /// <summary>Élargit le rayon ou la commune.</summary>
    public IAsyncRelayCommand WidenSearchCommand { get; }

    /// <summary>Choisit une commune (repli du refus de géolocalisation).</summary>
    public IAsyncRelayCommand<string> ChooseCommuneCommand { get; }

    /// <summary>Vrai si le mode « données réduites » est actif.</summary>
    public bool ReducedData => _dataSaving.ReducedData;

    /// <summary>Vrai si la carte peut s'afficher : ni « données réduites » (aucune tuile) ni hors connexion (liste en cache seulement).</summary>
    public bool MapAllowed => !ReducedData && !IsOffline;

    /// <summary>Vrai si l'écran montre la carte (bascule active et carte permise).</summary>
    public bool ShowMap => IsMapView && MapAllowed;

    /// <summary>Vrai si l'écran montre la liste.</summary>
    public bool ShowList => !ShowMap;

    /// <summary>Vrai si une recherche faite ne donne aucun résultat (l'écran propose d'élargir).</summary>
    public bool HasNoResults => HasSearched && Items.Count == 0 && !HasError && !IsBusy;

    /// <summary>Marqueurs de la page courante et de la patiente.</summary>
    public IReadOnlyList<MapMarker> Markers => MapMarkers.From(Items, UserPosition);

    /// <summary>Charge les référentiels (communes et spécialités) ; un échec laisse les listes vides, la recherche libre reste possible.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        Replace(Specialties, await _api.ListReferentialAsync("specialties", cancellationToken));
        Replace(Communes, await _api.ListReferentialAsync("communes", cancellationToken));
    }

    /// <summary>Lance la recherche (première page).</summary>
    public Task SearchAsync() => RunAsync(1, append: false);

    /// <summary>Charge la page suivante et l'ajoute à la liste.</summary>
    public Task LoadMoreAsync() => HasMore && !IsOffline ? RunAsync(_page + 1, append: true) : Task.CompletedTask;

    /// <summary>Demande la position (à l'usage) et cherche autour d'elle ; refus : la commune est demandée, aucune recherche n'est faite.</summary>
    public async Task UseMyLocationAsync()
    {
        ClearMessages();
        var position = await _location.GetCurrentAsync();
        if (position is null)
        {
            UserPosition = null;
            NeedsCommuneChoice = true;
            return;
        }

        NeedsCommuneChoice = false;
        UserPosition = position;
        CommuneCode = null;
        RadiusKm = SearchCriteria.DefaultRadiusKm;
        await SearchAsync();
    }

    /// <summary>Bascule liste et carte ; sans effet quand la carte n'est pas permise (aucune tuile n'est jamais demandée).</summary>
    public void ToggleMap()
    {
        IsMapView = MapAllowed && !IsMapView;
        NotifyDerived();
    }

    /// <summary>Élargit la recherche : rayon doublé (50 km au plus), puis commune retirée ; relance la recherche.</summary>
    public Task WidenSearchAsync()
    {
        if (UserPosition is not null && RadiusKm < MaxRadiusKm)
        {
            RadiusKm = Math.Min(MaxRadiusKm, RadiusKm * 2);
        }
        else if (CommuneCode is not null)
        {
            CommuneCode = null;
        }

        return SearchAsync();
    }

    /// <summary>Choisit une commune, abandonne la position et relance la recherche.</summary>
    public Task ChooseCommuneAsync(string? code)
    {
        CommuneCode = string.IsNullOrWhiteSpace(code) ? null : code;
        UserPosition = null;
        NeedsCommuneChoice = false;
        return SearchAsync();
    }

    /// <summary>Relit le paramètre « données réduites » (au retour des paramètres) : la carte est refermée si elle devient interdite.</summary>
    public void RefreshDataSaving()
    {
        if (!MapAllowed)
        {
            IsMapView = false;
        }

        NotifyDerived();
    }

    private static void Replace(ObservableCollection<ReferentialEntry> target, ApiResult<IReadOnlyList<ReferentialEntry>> result)
    {
        target.Clear();
        foreach (var entry in result.Value ?? [])
        {
            target.Add(entry);
        }
    }

    private async Task RunAsync(int page, bool append)
    {
        ClearMessages();
        if (!TryParseFee(out var maxFee))
        {
            FailWith("search.invalid_fee");
            return;
        }

        IsBusy = true;
        try
        {
            var generation = _cache.Generation;
            var result = await _api.SearchAsync(BuildCriteria(page, maxFee));
            if (result.IsSuccess)
            {
                ShowOnline(result.Value!, page, append, generation);
            }
            else if (page == 1 && result.Problem!.IsConnectivity() && _cache.LoadSearch() is { } cached)
            {
                ShowCached(cached);
            }
            else
            {
                Fail(result.Problem!);
            }
        }
        finally
        {
            IsBusy = false;
            NotifyDerived();
        }
    }

    private SearchCriteria BuildCriteria(int page, int? maxFee) => new()
    {
        Query = string.IsNullOrWhiteSpace(Query) ? null : Query.Trim(),
        Specialty = SpecialtyCode,
        Commune = CommuneCode,
        Position = UserPosition,
        RadiusKm = RadiusKm,
        AcceptsCmu = AcceptsCmu,
        MaxFeeXof = maxFee,
        Mode = Mode is null or AnyOption ? null : Mode,
        Gender = Gender is null or AnyOption ? null : Gender,
        Sort = Sort,
        Page = page,
        Fields = ReducedData ? ReducedFields : null,
    };

    private bool TryParseFee(out int? fee)
    {
        fee = null;
        if (string.IsNullOrWhiteSpace(MaxFeeText))
        {
            return true;
        }

        if (int.TryParse(MaxFeeText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            fee = value;
            return true;
        }

        return false;
    }

    private void ShowOnline(DirectorySearchPage result, int page, bool append, int generation)
    {
        if (!append)
        {
            Items.Clear();
        }

        foreach (var entry in result.Items)
        {
            Items.Add(entry);
        }

        _page = page;
        TotalCount = result.TotalCount;
        HasMore = result.HasMore;
        IsOffline = false;
        CachedAt = null;
        HasSearched = true;
        if (page == 1)
        {
            _cache.SaveSearch(new CachedSearch(result.Items.ToList(), result.TotalCount, _clock.GetUtcNow()), generation);
        }
    }

    private void ShowCached(CachedSearch cached)
    {
        Items.Clear();
        foreach (var entry in cached.Items)
        {
            Items.Add(entry);
        }

        _page = 1;
        TotalCount = cached.TotalCount;
        HasMore = false;
        IsOffline = true;
        CachedAt = cached.SavedAt;
        HasSearched = true;
        IsMapView = false;
    }

    private void NotifyDerived()
    {
        OnPropertyChanged(nameof(ReducedData));
        OnPropertyChanged(nameof(MapAllowed));
        OnPropertyChanged(nameof(ShowMap));
        OnPropertyChanged(nameof(ShowList));
        OnPropertyChanged(nameof(HasNoResults));
        OnPropertyChanged(nameof(Markers));
    }

    partial void OnIsMapViewChanged(bool value) => NotifyDerived();

    partial void OnIsOfflineChanged(bool value) => NotifyDerived();
}
