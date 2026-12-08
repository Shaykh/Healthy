using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Compte : connexion par OTP SMS, déverrouillage biométrique, état connecté et déconnexion (US-001, US-002).</summary>
public partial class AccountPage : ContentPage
{
    private readonly AccountViewModel _viewModel;
    private bool _initialized;

    public AccountPage(AccountViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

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
