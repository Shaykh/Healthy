using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Suppression du compte : confirmation explicite, date d'effet, refus motivé (US-006).</summary>
public partial class AccountDeletionPage : ContentPage
{
    private readonly AccountViewModel _account;

    public AccountDeletionPage(AccountDeletionViewModel viewModel, AccountViewModel account)
    {
        InitializeComponent();
        _account = account;
        BindingContext = viewModel;
    }

    /// <summary>La session locale est déjà fermée : l'écran Compte repasse à « non connecté », puis on y retourne.</summary>
    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await _account.SignOutCommand.ExecuteAsync(null);
        await Shell.Current.GoToAsync("//account");
    }
}
