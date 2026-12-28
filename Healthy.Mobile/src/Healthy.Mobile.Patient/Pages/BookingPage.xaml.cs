using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Controls;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Récapitulatif et confirmation d'un rendez-vous (US-031, US-032) ; la connexion se fait sans quitter l'écran, le choix est conservé.</summary>
public partial class BookingPage : ContentPage, IQueryAttributable
{
    private readonly BookingViewModel _viewModel;
    private readonly AccountViewModel _account;
    private readonly RegistrationGate _gate;
    private BookingRequest? _request;

    public BookingPage(BookingViewModel viewModel, AccountViewModel account, RegistrationGate gate)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _account = account;
        _gate = gate;
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, _) => Refresh();
        viewModel.Persons.CollectionChanged += (_, _) => PersonButtons.Build(PersonChoices, viewModel.Persons, viewModel.SelectPerson);
        viewModel.AlternativeDays.CollectionChanged += (_, _) => Alternatives.Days = viewModel.AlternativeDays.ToList();
    }

    /// <inheritdoc />
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("request", out var value) && value is BookingRequest request)
        {
            _request = request;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_request is { } request)
        {
            await _viewModel.LoadAsync(request);
            Refresh();
        }
    }

    private void Refresh()
    {
        var culture = CultureInfo.CurrentUICulture;
        WhenLabel.Text = AbidjanTime.ToLocal(_viewModel.When).ToString("f", culture);
        FeeLabel.Text = _viewModel.FeeXof is { } fee ? string.Format(culture, UiLocalizer.Current.Get("booking.price"), fee) : string.Empty;
        CancellationLabel.Text = _viewModel.FreeCancellationHours is { } hours
            ? string.Format(culture, UiLocalizer.Current.Get("booking.cancellation_rule"), hours)
            : string.Empty;
        PersonButtons.Mark(PersonChoices, _viewModel.SelectedPerson);
    }

    private async void OnSignInClicked(object? sender, EventArgs e)
    {
        await _account.InitializeAsync();
        await (_account.IsLocked ? _account.UnlockCommand : _account.SignInCommand).ExecuteAsync(null);
        if (_account.IsSignedIn && !await RegistrationRedirect.GoIfIncompleteAsync(_gate))
        {
            await LoadAsync();
        }
    }

    private void OnAlternativeSelected(object? sender, SlotModel slot) => _viewModel.ChooseAlternative(slot);

    private async void OnConfirmClicked(object? sender, EventArgs e) => await _viewModel.ConfirmAsync();

    private async void OnSeeAppointmentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("../appointments");
}
