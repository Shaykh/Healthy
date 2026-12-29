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
        viewModel.PropertyChanged += async (_, e) =>
        {
            Refresh();
            // Créneau retenu : l'écran de paiement remplace le récapitulatif, à l'adresse propre au rendez-vous.
            if (e.PropertyName == nameof(BookingViewModel.PendingPayment) && viewModel.PendingPayment is { } held)
            {
                await Shell.Current.GoToAsync($"../payment?appointmentId={held.Id}");
            }
        };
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
        var offersOnline = _viewModel.OnlineAllowed;
        var deposit = _viewModel.OnlineAmountKind == OnlineAmountKinds.Deposit;
        PayOnSiteLabel.IsVisible = !offersOnline;
        OnlineAmountLabel.Text = offersOnline && _viewModel.OnlineAmountXof is { } amount
            ? string.Format(culture, UiLocalizer.Current.Get(deposit ? "booking.online_deposit" : "booking.online_full"), amount)
            : string.Empty;
        LateRuleLabel.Text = offersOnline && _viewModel.OnlineAmountXof is { } paid
            ? string.Format(culture, UiLocalizer.Current.Get(_viewModel.DepositRetainedWhenLate ? "booking.late_retained" : "booking.late_refunded"), paid)
            : string.Empty;
        DepositOnlineLabel.IsVisible = offersOnline && deposit && _viewModel.OnSiteAllowed;
        PaymentModeChoices.IsVisible = offersOnline && _viewModel.OnSiteAllowed && _viewModel.IsSignedIn;
        OnlineChoice.IsChosen = _viewModel.IsOnline;
        OnSiteChoice.IsChosen = _viewModel.PaymentMode == PaymentModes.OnSite;
        ConfirmAction.Text = UiLocalizer.Current.Get(_viewModel.IsOnline ? "booking.confirm_online" : "booking.confirm");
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

    private void OnOnlineClicked(object? sender, EventArgs e) => _viewModel.SelectPaymentMode(PaymentModes.Online);

    private void OnOnSiteClicked(object? sender, EventArgs e) => _viewModel.SelectPaymentMode(PaymentModes.OnSite);

    private async void OnConfirmClicked(object? sender, EventArgs e) => await _viewModel.ConfirmAsync();

    private async void OnSeeAppointmentsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("../appointments");
}
