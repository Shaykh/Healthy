using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Fiche publique d'un établissement (US-024) : sites, horaires, point de repère, moyens de paiement, praticiens publiés.</summary>
[QueryProperty(nameof(ProfileId), "id")]
public partial class EstablishmentPage : ContentPage
{
    private readonly EstablishmentViewModel _viewModel;

    public EstablishmentPage(EstablishmentViewModel viewModel, DirectoryOptions options)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        SiteMap.CreateWhenReached(Scroller);
        SiteMap.Configure(options);
        viewModel.PropertyChanged += (_, _) => Refresh();
    }

    /// <summary>Identifiant de la fiche (paramètre de navigation <c>id</c>), reçu de la recherche, des favoris ou du lien partagé. Ne pas nommer <c>Id</c> : masquerait <c>Element.Id</c> (ANO-14-10).</summary>
    public string? ProfileId { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(ProfileId, out var id) && _viewModel.Profile?.Id == id)
        {
            await _viewModel.RefreshAsync();
        }
        else if (id != Guid.Empty)
        {
            await _viewModel.LoadAsync(id);
        }

        Refresh();
    }

    private void Refresh()
    {
        FavoriteButton.Text = UiLocalizer.Current.Get(_viewModel.IsFavorite ? "profile.favorite_remove" : "profile.favorite_add");
        SiteMap.Markers = _viewModel.MapPosition is { } position ? [new MapMarker(null, null, _viewModel.Profile?.Name ?? string.Empty, position)] : [];
        SiteMap.IsActive = _viewModel.MapAllowed;
    }

    private async void OnFavoriteClicked(object? sender, EventArgs e) => await _viewModel.ToggleFavoriteAsync();

    private async void OnShareClicked(object? sender, EventArgs e) => await _viewModel.ShareAsync();

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnRouteClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is SiteModel site)
        {
            await _viewModel.OpenRouteAsync(site);
        }
    }

    private async void OnPractitionerTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is PractitionerSummaryModel practitioner)
        {
            await Shell.Current.GoToAsync($"professional?id={practitioner.Id}");
        }
    }
}
