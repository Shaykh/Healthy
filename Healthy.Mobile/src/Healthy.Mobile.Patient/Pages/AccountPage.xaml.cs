using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Compte : connexion par OTP SMS, déverrouillage biométrique, état connecté et déconnexion (US-001, US-002).</summary>
public partial class AccountPage : ContentPage
{
    private readonly AccountViewModel _viewModel;
    private readonly RegistrationGate _gate;
    private bool _initialized;

    public AccountPage(AccountViewModel viewModel, RegistrationGate gate)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _gate = gate;
        BindingContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    /// <summary>
    /// À la connexion, un compte sans profil, ou dont les consentements initiaux n'ont jamais été accordés, est dirigé vers la fin d'inscription (US-001 c4, RG-009).
    /// </summary>
    private async void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // La connexion demandée depuis un autre écran (récapitulatif) y est traitée : pas de seconde redirection.
        if (e.PropertyName != nameof(AccountViewModel.State) || !_viewModel.IsSignedIn || Shell.Current?.CurrentPage != this)
        {
            return;
        }

        await RegistrationRedirect.GoIfIncompleteAsync(_gate);
    }

    private async void OnAppointmentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("appointments");

    private async void OnPaymentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("payments");

    private async void OnWaitlistClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("waitlist");

    private async void OnNotificationsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("notifications");

    private async void OnPreferencesClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("preferences");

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
