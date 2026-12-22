using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Pro.Pages;

/// <summary>
/// Compte de Seneya Pro : connexion (mot de passe et TOTP par la page Keycloak), déverrouillage biométrique, choix de l'établissement actif, déconnexion.
/// À la déconnexion, l'établissement mémorisé et l'agenda en cache sont effacés.
/// </summary>
public partial class AccountPage : ContentPage
{
    private readonly AccountViewModel _account;
    private readonly EstablishmentChoiceViewModel _establishments;
    private readonly IActiveEstablishment _active;
    private readonly IAgendaCache _cache;
    private bool _initialized;

    public AccountPage(AccountViewModel account, EstablishmentChoiceViewModel establishments, IActiveEstablishment active, IAgendaCache cache)
    {
        InitializeComponent();
        _account = account;
        _establishments = establishments;
        _active = active;
        _cache = cache;
        BindingContext = account;
        account.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName != nameof(AccountViewModel.State))
            {
                return;
            }

            if (account.IsSignedIn)
            {
                await _establishments.LoadAsync();
                RefreshEstablishments();
            }
            else if (account.IsSignedOut)
            {
                _active.Clear();
                _cache.Clear();
            }
        };
    }

    /// <summary>Au premier affichage : décision de démarrage, puis déverrouillage si une session de moins de 12 heures existe.</summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_initialized)
        {
            _initialized = true;
            await _account.InitializeAsync();
            if (_account.IsLocked)
            {
                await _account.UnlockCommand.ExecuteAsync(null);
            }
        }

        if (_account.IsSignedIn)
        {
            await _establishments.LoadAsync();
            RefreshEstablishments();
        }
    }

    private void RefreshEstablishments()
    {
        NoEstablishmentLabel.IsVisible = _establishments.HasNoEstablishment;
        ChooseLabel.IsVisible = _establishments.NeedsChoice;
        CurrentLabel.IsVisible = _establishments.CurrentName.Length > 0;
        CurrentLabel.Text = $"{UiLocalizer.Current.Get("establishment.current")} : {_establishments.CurrentName}";
        Choices.Children.Clear();
        var showChoices = _establishments.Choices.Count > 1;
        foreach (var choice in _establishments.Choices.Where(_ => showChoices))
        {
            var button = new Button { Text = choice.Name, Margin = new Thickness(0, 0, 8, 8), AutomationId = $"Establishment-{choice.Name}" };
            var chosen = choice.Id == _active.CurrentId;
            button.Style = (Style?)Application.Current?.Resources[chosen ? "HyButton" : "HySecondaryButton"];
            SemanticProperties.SetDescription(button, choice.Name);
            button.Clicked += (_, _) =>
            {
                _establishments.Select(choice.Id);
                RefreshEstablishments();
            };
            Choices.Children.Add(button);
        }
    }
}
