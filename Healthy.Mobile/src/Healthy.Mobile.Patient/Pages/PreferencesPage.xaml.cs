using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Préférences de notification (US-046) ; les SMS obligatoires ne se règlent pas (RG-049).</summary>
public partial class PreferencesPage : ContentPage
{
    private readonly NotificationPreferencesViewModel _viewModel;

    public PreferencesPage(NotificationPreferencesViewModel viewModel)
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

    private async void OnSaveClicked(object? sender, EventArgs e) => await _viewModel.SaveAsync();
}
