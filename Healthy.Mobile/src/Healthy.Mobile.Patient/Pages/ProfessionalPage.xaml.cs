using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Fiche publique d'un praticien (US-023, US-025 à US-027) : actes, tarifs, acompte, lieux, itinéraire, partage, favori après connexion.</summary>
[QueryProperty(nameof(ProfileId), "id")]
public partial class ProfessionalPage : ContentPage
{
    private readonly ProfessionalViewModel _viewModel;

    public ProfessionalPage(ProfessionalViewModel viewModel, DirectoryOptions options)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        SiteMap.Configure(options);
        viewModel.PropertyChanged += (_, _) => Refresh();
    }

    /// <summary>Identifiant de la fiche (paramètre de navigation <c>id</c>), reçu de la recherche, des favoris ou du lien partagé. Ne pas nommer <c>Id</c> : masquerait <c>Element.Id</c> (ANO-14-10).</summary>
    public string? ProfileId { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(ProfileId, out var id))
        {
            await _viewModel.LoadAsync(id);
        }

        Refresh();
    }

    private void Refresh()
    {
        FavoriteButton.Text = UiLocalizer.Current.Get(_viewModel.IsFavorite ? "profile.favorite_remove" : "profile.favorite_add");
        SiteMap.Markers = _viewModel.MapPosition is { } position ? [new MapMarker(null, null, _viewModel.Profile?.DisplayName ?? string.Empty, position)] : [];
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
}
