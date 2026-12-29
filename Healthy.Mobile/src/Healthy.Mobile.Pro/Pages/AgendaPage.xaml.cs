using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Controls;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Pro.Pages;

/// <summary>Agenda en lecture seule (US-041, D12) : jour et semaine de l'établissement actif ; hors connexion, dernier agenda lu marqué « Données du &lt;date&gt; ».</summary>
public partial class AgendaPage : ContentPage
{
    private readonly AgendaViewModel _viewModel;
    private readonly IAccessTokenSource _tokens;

    public AgendaPage(AgendaViewModel viewModel, IAccessTokenSource tokens)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _tokens = tokens;
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, _) => Refresh();
        viewModel.Practitioners.CollectionChanged += (_, _) => BuildPractitioners();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var signedIn = _tokens.AccessToken is not null;
        SignInLabel.IsVisible = !signedIn;
        AgendaContent.IsVisible = signedIn;
        if (signedIn)
        {
            await _viewModel.InitializeAsync();
            Refresh();
        }
    }

    private void Refresh()
    {
        OfflineLabel.Text = _viewModel.IsFromCache && _viewModel.CachedAt is { } savedAt
            ? string.Format(System.Globalization.CultureInfo.CurrentUICulture, UiLocalizer.Current.Get("agenda.cached_data"), AbidjanDisplay(savedAt))
            : UiLocalizer.Current.Get("agenda.offline_empty");
        var day = _viewModel.View == AgendaView.Day;
        DayChoice.IsChosen = day;
        WeekChoice.IsChosen = !day;
        foreach (var button in PractitionerChoices.Children.OfType<SelectionButton>())
        {
            button.IsChosen = button.BindingContext is AgendaPractitionerModel practitioner && practitioner.Id == _viewModel.SelectedPractitionerId;
        }
    }

    private static string AbidjanDisplay(DateTimeOffset instant) =>
        Healthy.Mobile.Core.Appointments.AbidjanTime.ToLocal(instant).ToString("g", System.Globalization.CultureInfo.CurrentUICulture);

    private void BuildPractitioners()
    {
        PractitionerChoices.Children.Clear();
        foreach (var practitioner in _viewModel.Practitioners)
        {
            var button = new SelectionButton
            {
                Text = practitioner.DisplayName,
                BindingContext = practitioner,
                IsChosen = practitioner.Id == _viewModel.SelectedPractitionerId,
                AutomationId = $"Practitioner-{practitioner.DisplayName}",
            };
            button.Clicked += async (_, _) => await _viewModel.SelectPractitionerAsync(practitioner.Id);
            PractitionerChoices.Children.Add(button);
        }
    }

    private async void OnDayClicked(object? sender, EventArgs e) => await _viewModel.SetViewAsync(AgendaView.Day);

    private async void OnWeekClicked(object? sender, EventArgs e) => await _viewModel.SetViewAsync(AgendaView.Week);

    private async void OnPreviousClicked(object? sender, EventArgs e) => await _viewModel.ShiftAsync(-1);

    private async void OnNextClicked(object? sender, EventArgs e) => await _viewModel.ShiftAsync(1);

    private async void OnNextAppointmentClicked(object? sender, EventArgs e) => await _viewModel.GoToNextAppointmentAsync();

    private async void OnTodayClicked(object? sender, EventArgs e) => await _viewModel.GoToTodayAsync();
}
