using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.Patient.Controls;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Recherche de l'annuaire (US-020 à US-022) : publique, sans compte ; liste ou carte, filtres, autour de moi, données réduites.</summary>
[QueryProperty(nameof(AcceptsCmu), "acceptsCmu")]
public partial class SearchPage : ContentPage
{
    private readonly SearchViewModel _viewModel;
    private readonly DirectoryOptions _options;
    private readonly IDataSavingSettings _dataSaving;
    private bool _initialized;
    private bool _updatingSwitch;
    private MapMarker? _previewed;
    private IReadOnlyList<ReferentialEntry> _specialties = [];
    private IReadOnlyList<ReferentialEntry> _communes = [];

    public SearchPage(SearchViewModel viewModel, DirectoryOptions options, IDataSavingSettings dataSaving)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _options = options;
        _dataSaving = dataSaving;
        BindingContext = viewModel;
        ResultsMap.Configure(options);
        ResultsMap.MarkerSelected += OnMarkerSelected;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SearchViewModel.ShowMap))
            {
                ApplyViewMode();
            }
        };
        // La hauteur du panneau change avec son contenu (filtres ouverts, choix de la commune…), celle de la page avec l'orientation
        // et celle du bandeau avec l'affichage d'un message (REV-14-011).
        SearchPanel.SizeChanged += (_, _) => ApplyRowHeights();
        Root.SizeChanged += (_, _) => ApplyRowHeights();
        Banner.SizeChanged += (_, _) => ApplyRowHeights();
        ApplyViewMode();
    }

    /// <summary>
    /// Vue liste ou carte (ANO-14-08, ANO-14-12, ANO-14-13). Le panneau de recherche reste toujours l'en-tête de la liste : le déplacer vers un autre parent
    /// arrête l'application sur Android (la vue native reste attachée à l'ancien). Changent la source des résultats (aucun en vue carte), les hauteurs
    /// des lignes et le bouton marqué comme vue active (rempli ; l'autre en style secondaire), comme sur le web (ANO-14-06).
    /// </summary>
    private void ApplyViewMode()
    {
        var map = _viewModel.ShowMap;
        ResultsList.ItemsSource = map ? null : _viewModel.Items;
        MarkViewButton(ListViewButton, SearchViewButtons.IsActive(SearchViewKind.List, map));
        MarkViewButton(MapViewButton, SearchViewButtons.IsActive(SearchViewKind.Map, map));
        ApplyRowHeights();
    }

    /// <summary>Bouton de la vue affichée : style implicite (principal, rempli) et indication « Vue affichée » ; sinon style secondaire.</summary>
    private static void MarkViewButton(Button button, bool active)
    {
        var secondary = Application.Current!.Resources.TryGetValue("HySecondaryButton", out var style) ? (Style)style : null;
        button.Style = active ? null : secondary;
        SemanticProperties.SetHint(button, active ? UiLocalizer.Current.Get("search.view.active") : string.Empty);
    }

    /// <summary>
    /// Vue liste : la liste (panneau puis résultats) prend tout l'écran, la carte rien. Vue carte : le panneau prend sa hauteur naturelle, sans défilement
    /// (limitée par <see cref="SearchMapLayout"/>), et la carte le reste ; avant la première mesure, un tiers et deux tiers.
    /// </summary>
    private void ApplyRowHeights()
    {
        if (!_viewModel.ShowMap)
        {
            Root.RowDefinitions[1].Height = GridLength.Star;
            Root.RowDefinitions[2].Height = new GridLength(0);
            return;
        }

        var available = Root.Height - Root.Padding.VerticalThickness - Banner.Height - (2 * Root.RowSpacing);
        var panel = SearchMapLayout.PanelHeight(SearchPanel.Height, available);
        Root.RowDefinitions[1].Height = panel is { } height ? new GridLength(height) : GridLength.Star;
        Root.RowDefinitions[2].Height = panel is null ? new GridLength(2, GridUnitType.Star) : GridLength.Star;
    }

    /// <summary>Texte « true » : ouvre la recherche avec le filtre « CMU acceptée » (depuis l'écran Couverture).</summary>
    public string? AcceptsCmu { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _updatingSwitch = true;
        ReducedSwitch.IsToggled = _dataSaving.ReducedData;
        _updatingSwitch = false;
        _viewModel.RefreshDataSaving();

        if (!_initialized)
        {
            _initialized = true;
            await _viewModel.InitializeAsync();
            _specialties = _viewModel.Specialties.ToList();
            _communes = _viewModel.Communes.ToList();
            Fill(SpecialtyPicker, _specialties, "search.any_feminine");
            Fill(CommunePicker, _communes, "search.any_feminine");
            Fill(ChoicePicker, _communes, null);
        }

        if (string.Equals(AcceptsCmu, "true", StringComparison.OrdinalIgnoreCase))
        {
            AcceptsCmu = null;
            _viewModel.AcceptsCmu = true;
            await _viewModel.SearchAsync();
        }
    }

    private static void Fill(Picker picker, IReadOnlyList<ReferentialEntry> entries, string? anyKey)
    {
        var labels = new List<string>();
        if (anyKey is not null)
        {
            labels.Add(UiLocalizer.Current.Get(anyKey));
        }

        labels.AddRange(entries.Select(e => e.Label));
        picker.ItemsSource = labels;
        if (anyKey is not null)
        {
            picker.SelectedIndex = 0;
        }
    }

    private static string? CodeAt(Picker picker, IReadOnlyList<ReferentialEntry> entries, bool hasAnyEntry)
    {
        var index = picker.SelectedIndex - (hasAnyEntry ? 1 : 0);
        return index >= 0 && index < entries.Count ? entries[index].Code : null;
    }

    private void OnSpecialtyChanged(object? sender, EventArgs e) => _viewModel.SpecialtyCode = CodeAt(SpecialtyPicker, _specialties, true);

    private void OnCommuneChanged(object? sender, EventArgs e) => _viewModel.CommuneCode = CodeAt(CommunePicker, _communes, true);

    private async void OnChoiceCommuneChanged(object? sender, EventArgs e)
    {
        if (CodeAt(ChoicePicker, _communes, false) is { } code)
        {
            await _viewModel.ChooseCommuneAsync(code);
        }
    }

    private void OnFiltersClicked(object? sender, EventArgs e) => FiltersPanel.IsVisible = !FiltersPanel.IsVisible;

    private void OnListClicked(object? sender, EventArgs e) => _viewModel.IsMapView = false;

    private void OnMapClicked(object? sender, EventArgs e)
    {
        if (!_viewModel.IsMapView)
        {
            _viewModel.ToggleMap();
        }
    }

    private async void OnCoverageClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("coverage");

    private void OnReducedToggled(object? sender, ToggledEventArgs e)
    {
        if (_updatingSwitch)
        {
            return;
        }

        _dataSaving.ReducedData = e.Value;
        _viewModel.RefreshDataSaving();
        PreviewCard.IsVisible = false;
    }

    private async void OnResultTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DirectoryEntryModel entry)
        {
            await OpenAsync(entry.Kind, entry.Id);
        }
    }

    private void OnMarkerSelected(object? sender, MapMarker marker)
    {
        _previewed = marker;
        PreviewTitle.Text = marker.Title;
        PreviewCard.IsVisible = true;
    }

    private async void OnPreviewOpenClicked(object? sender, EventArgs e)
    {
        if (_previewed is { Id: { } id, Kind: { } kind })
        {
            await OpenAsync(kind, id);
        }
    }

    private static Task OpenAsync(string kind, Guid id) =>
        Shell.Current.GoToAsync(kind == DirectoryKinds.Establishment ? $"establishment?id={id}" : $"professional?id={id}");
}
