using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Profil du patient : identité, adresse, commune, contact d'urgence, couverture déclarative (US-003).</summary>
public partial class ProfilePage : ContentPage
{
    private readonly ProfileViewModel _viewModel;

    public ProfilePage(ProfileViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    /// <summary>Charge le profil ; un compte sans profil est dirigé vers la fin d'inscription.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
        if (_viewModel.NeedsRegistration)
        {
            await Shell.Current.GoToAsync("onboarding");
        }
    }
}
