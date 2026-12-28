using System.Globalization;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Suppression du compte : confirmation explicite, date d'effet, refus motivé (US-006).</summary>
public partial class AccountDeletionPage : ContentPage
{
    private readonly AccountViewModel _account;
    private readonly AccountDeletionViewModel _viewModel;

    public AccountDeletionPage(AccountDeletionViewModel viewModel, AccountViewModel account)
    {
        InitializeComponent();
        _account = account;
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AccountDeletionViewModel.UpcomingCount) or nameof(AccountDeletionViewModel.IsUpcomingUnknown))
            {
                ShowUpcoming();
            }
        };
    }

    /// <summary>Relit les rendez-vous à venir, y compris au retour de « Mes rendez-vous ».</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private void ShowUpcoming()
    {
        var texts = UiLocalizer.Current;
        UpcomingLabel.Text = _viewModel.HasUpcoming ? string.Format(CultureInfo.CurrentUICulture, texts.Get("deletion.upcoming"), _viewModel.UpcomingCount) : string.Empty;
        AppointmentsButton.IsVisible = _viewModel.HasUpcoming || _viewModel.IsUpcomingUnknown;
        if (AppointmentsButton.IsVisible)
        {
            SemanticScreenReader.Announce(_viewModel.HasUpcoming ? UpcomingLabel.Text : texts.Get("deletion.upcoming_unknown"));
        }
    }

    private async void OnAppointmentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("appointments");

    /// <summary>La session locale est déjà fermée : l'écran Compte repasse à « non connecté », puis on y retourne.</summary>
    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await _account.SignOutCommand.ExecuteAsync(null);
        await Shell.Current.GoToAsync("//account");
    }
}
