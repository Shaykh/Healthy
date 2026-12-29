using BruTile;
using BruTile.Predefined;
using BruTile.Web;
using Healthy.Mobile.Core.Directory;
using Mapsui;
using Mapsui.Projections;
using Mapsui.Tiling.Layers;
using Mapsui.UI.Maui;
using Position = Mapsui.UI.Maui.Position;

namespace Healthy.Mobile.Patient.Controls;

/// <summary>
/// Carte Mapsui (D12) des résultats ou d'un site. <b>Aucune tuile n'est demandée tant que <see cref="IsActive"/> est faux</b> : la carte n'est créée
/// qu'à l'activation et détruite à la désactivation (mode « données réduites », hors connexion, onglet liste). L'URL des tuiles et l'attribution
/// viennent de la configuration d'exécution (<see cref="DirectoryOptions"/>), jamais d'une clé.
/// </summary>
public sealed class DirectoryMapView : ContentView
{
    /// <summary>Vrai pour créer la carte et charger les tuiles.</summary>
    public static readonly BindableProperty IsActiveProperty = BindableProperty.Create(
        nameof(IsActive), typeof(bool), typeof(DirectoryMapView), false, propertyChanged: (b, _, _) => ((DirectoryMapView)b).Rebuild());

    /// <summary>Marqueurs à afficher.</summary>
    public static readonly BindableProperty MarkersProperty = BindableProperty.Create(
        nameof(Markers), typeof(IReadOnlyList<MapMarker>), typeof(DirectoryMapView), null,
        propertyChanged: (b, before, after) => ((DirectoryMapView)b).OnMarkersChanged((IReadOnlyList<MapMarker>?)before, (IReadOnlyList<MapMarker>?)after));

    /// <summary>La politique d'usage d'OpenStreetMap exige un <c>User-Agent</c> identifiant l'application.</summary>
    private const string TileUserAgent = "Seneya-Patient/1.0 (annuaire)";

    private MapView? _mapView;
    private DirectoryOptions? _options;
    private ScrollView? _scroller;

    /// <summary>Vrai si la carte est affichée.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Marqueurs affichés (résultats, position de la patiente, ou site unique).</summary>
    public IReadOnlyList<MapMarker>? Markers
    {
        get => (IReadOnlyList<MapMarker>?)GetValue(MarkersProperty);
        set => SetValue(MarkersProperty, value);
    }

    /// <summary>Déclenché quand la patiente touche un marqueur de résultat (aperçu puis fiche).</summary>
    public event EventHandler<MapMarker>? MarkerSelected;

    /// <summary>Configuration des tuiles (URL et attribution) ; à renseigner avant l'activation.</summary>
    public void Configure(DirectoryOptions options)
    {
        _options = options;
        Rebuild();
    }

    /// <summary>Ne crée la carte que lorsqu'on y arrive en faisant défiler la page : la créer à l'ouverture figeait la fiche (ANO-17-011).</summary>
    public void CreateWhenReached(ScrollView scroller)
    {
        _scroller = scroller;
        scroller.Scrolled += (_, _) => CreateIfReached();
        // Après la mise en page en cours : la position de la carte n'est connue qu'ensuite.
        SizeChanged += (_, _) => Dispatcher.Dispatch(CreateIfReached);
        scroller.SizeChanged += (_, _) => Dispatcher.Dispatch(CreateIfReached);
    }

    private void CreateIfReached()
    {
        if (_mapView is null && IsActive && IsReached())
        {
            Rebuild();
        }
    }

    private bool IsReached()
    {
        if (_scroller is null)
        {
            return true;
        }

        if (Height <= 0 || _scroller.Height <= 0)
        {
            return false;
        }

        var top = 0d;
        for (Element? element = this; element is VisualElement visual && element != _scroller; element = element.Parent)
        {
            top += visual.Y;
        }

        return top < _scroller.ScrollY + _scroller.Height;
    }

    /// <summary>Des marqueurs identiques ne changent rien ; d'autres remplacent les épingles sans recréer la carte.</summary>
    private void OnMarkersChanged(IReadOnlyList<MapMarker>? before, IReadOnlyList<MapMarker>? after)
    {
        if ((before ?? []).SequenceEqual(after ?? []))
        {
            return;
        }

        if (_mapView is null)
        {
            Rebuild();
            return;
        }

        _mapView.Pins.Clear();
        ShowMarkers();
    }

    private void Rebuild()
    {
        Teardown();
        if (!IsActive || _options is null || !IsReached())
        {
            return;
        }

        var map = new Mapsui.Map();
        map.Layers.Add(new TileLayer(new HttpTileSource(
            new GlobalSphericalMercator(),
            _options.TileUrlTemplate,
            name: "directory-tiles",
            attribution: new Attribution(_options.TileAttribution),
            configureHttpRequestMessage: request => request.Headers.UserAgent.ParseAdd(TileUserAgent))));
        _mapView = new MapView
        {
            Map = map,
            IsMyLocationButtonVisible = false,
            IsNorthingButtonVisible = false,
            IsZoomButtonVisible = true,
        };
        _mapView.PinClicked += OnPinClicked;

        var attribution = new Label { Text = _options.TileAttribution, FontSize = 10, HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.End, Margin = new Thickness(4) };
        attribution.SetAppThemeColor(Label.TextColorProperty, ResourceColor("HyTextSecondaryLight"), ResourceColor("HyTextSecondaryDark"));
        attribution.SetAppThemeColor(VisualElement.BackgroundColorProperty, ResourceColor("HySurfaceDefaultLight"), ResourceColor("HySurfaceDefaultDark"));
        var grid = new Grid();
        grid.Children.Add(_mapView);
        grid.Children.Add(attribution);
        Content = grid;

        ShowMarkers();
    }

    private void Teardown()
    {
        if (_mapView is not null)
        {
            _mapView.PinClicked -= OnPinClicked;
            _mapView.Pins.Clear();
            _mapView.Map?.Dispose();
            _mapView = null;
        }

        Content = null;
    }

    private void ShowMarkers()
    {
        if (_mapView is null)
        {
            return;
        }

        var markers = Markers ?? [];
        foreach (var marker in markers)
        {
            _mapView.Pins.Add(new Pin(_mapView)
            {
                Label = marker.Title,
                Position = new Position(marker.Position.Latitude, marker.Position.Longitude),
                Type = PinType.Pin,
                Color = marker.IsUser ? ResourceColor("HyInfoSolidLight") : ResourceColor("HyPrimaryDefaultLight"),
                Tag = marker,
            });
        }

        if (markers.Count == 0)
        {
            return;
        }

        var points = markers.Select(m => SphericalMercator.FromLonLat(m.Position.Longitude, m.Position.Latitude)).ToList();
        if (points.Count == 1)
        {
            _mapView.Map.Navigator.CenterOnAndZoomTo(new MPoint(points[0].x, points[0].y), 4.8);
            return;
        }

        var box = new MRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y)).Grow(300);
        _mapView.Map.Navigator.ZoomToBox(box);
    }

    private void OnPinClicked(object? sender, PinClickedEventArgs e)
    {
        if (e.Pin?.Tag is MapMarker { IsUser: false } marker)
        {
            MarkerSelected?.Invoke(this, marker);
        }

        e.Handled = true;
    }

    private static Color ResourceColor(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color ? color : Colors.Transparent;
}
