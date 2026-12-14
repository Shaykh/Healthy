using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Profil du patient : identité, adresse, commune, contact d'urgence, couverture déclarative (US-003).</summary>
public partial class ProfilePage : ContentPage
{
    private readonly ProfileViewModel _viewModel;
    private readonly RegistrationGate _gate;

    public ProfilePage(ProfileViewModel viewModel, RegistrationGate gate)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _gate = gate;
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
        else
        {
            await RegistrationRedirect.GoIfIncompleteAsync(_gate);
        }
    }
}
