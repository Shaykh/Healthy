using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Compte : connexion par OTP SMS, déverrouillage biométrique, état connecté et déconnexion (US-001, US-002).</summary>
public partial class AccountPage : ContentPage
{
    private readonly AccountViewModel _viewModel;
    private readonly IPatientAccountApi _patients;
    private bool _initialized;

    public AccountPage(AccountViewModel viewModel, IPatientAccountApi patients)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _patients = patients;
        BindingContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    /// <summary>
    /// À la connexion, un compte sans profil (<c>404</c>) est dirigé vers la fin d'inscription : profil puis consentements (US-001 c4, RG-009).
    /// </summary>
    private async void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AccountViewModel.State) || !_viewModel.IsSignedIn)
        {
            return;
        }

        var profile = await _patients.GetProfileAsync();
        if (profile.Problem is { Status: 404 })
        {
            await Shell.Current.GoToAsync("onboarding");
        }
    }

    private async void OnProfileClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("profile");

    private async void OnDependentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("dependents");

    private async void OnConsentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("consents");

    private async void OnDeletionClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("deletion");

    /// <summary>Au premier affichage : décision de démarrage, puis demande de déverrouillage si une session de moins de 90 jours existe.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        await _viewModel.InitializeAsync();
        if (_viewModel.IsLocked)
        {
            await _viewModel.UnlockCommand.ExecuteAsync(null);
        }
    }
}
