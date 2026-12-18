using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Mes favoris (US-027) : liste, retrait, fiches indisponibles grisées, derniers favoris hors connexion.</summary>
public partial class FavoritesPage : ContentPage
{
    private readonly FavoritesViewModel _viewModel;

    public FavoritesPage(FavoritesViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnOpenClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is FavoriteItem item)
        {
            var favorite = item.Favorite;
            await Shell.Current.GoToAsync(favorite.TargetKind == DirectoryKinds.Establishment ? $"establishment?id={favorite.TargetId}" : $"professional?id={favorite.TargetId}");
        }
    }

    private async void OnRemoveClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is FavoriteItem item)
        {
            await _viewModel.RemoveCommand.ExecuteAsync(item);
        }
    }
}
