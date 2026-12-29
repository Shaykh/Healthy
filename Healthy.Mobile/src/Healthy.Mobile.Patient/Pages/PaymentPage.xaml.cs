using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Payments;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Controls;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>
/// Paiement en ligne d'un rendez-vous (US-060, US-063), à l'adresse propre au rendez-vous (<c>payment?appointmentId=</c>) : rouvert, il relit l'état
/// auprès du serveur. La page appelle l'écran quatre fois par seconde tant qu'elle est affichée.
/// </summary>
[QueryProperty(nameof(AppointmentRef), "appointmentId")]
public partial class PaymentPage : ContentPage
{
    private readonly PaymentViewModel _viewModel;
    private IDispatcherTimer? _timer;

    public PaymentPage(PaymentViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        BuildChannels();
        viewModel.PropertyChanged += (_, _) => Refresh();
    }

    /// <summary>Identifiant du rendez-vous (paramètre de navigation <c>appointmentId</c>).</summary>
    public string? AppointmentRef { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _timer ??= CreateTimer();
        _timer.Start();
        if (Guid.TryParse(AppointmentRef, out var id))
        {
            await _viewModel.LoadAsync(id);
            Refresh();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _timer?.Stop();
        // Le numéro saisi ne survit pas à l'écran.
        _viewModel.PayerPhone = string.Empty;
    }

    private IDispatcherTimer CreateTimer()
    {
        var timer = Dispatcher.CreateTimer();
        // Un pas d'une seconde dérive et finit par sauter une valeur (ANO-17-012) ; l'écran n'est redessiné que si la seconde change.
        timer.Interval = TimeSpan.FromMilliseconds(250);
        timer.Tick += async (_, _) => await _viewModel.TickAsync();
        return timer;
    }

    private void BuildChannels()
    {
        foreach (var channel in _viewModel.Channels)
        {
            var button = new SelectionButton
            {
                Text = UiLocalizer.Current.Get($"payment.channel.{channel}"),
                AutomationId = $"Channel-{channel}",
                ClassId = channel,
                HorizontalOptions = LayoutOptions.Fill,
            };
            button.Clicked += (_, _) => _viewModel.SelectChannel(channel);

            // Pictogramme neutre (carte ou téléphone), jamais le logo d'un opérateur (D17) ; le nom porte l'information.
            var glyph = new Label { Text = channel == PaymentChannels.Card ? "\ue870" : "\ue325", VerticalOptions = LayoutOptions.Center };
            glyph.SetDynamicResource(StyleProperty, "HyBody");
            glyph.FontFamily = "MaterialSymbolsRounded";
            glyph.FontSize = 24;
            AutomationProperties.SetIsInAccessibleTree(glyph, false);

            var row = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], ColumnSpacing = 8 };
            row.Add(glyph, 0);
            row.Add(button, 1);
            ChannelChoices.Children.Add(row);
        }
    }

    private void Refresh()
    {
        var culture = CultureInfo.CurrentUICulture;
        var localizer = UiLocalizer.Current;
        var appointment = _viewModel.Appointment;
        SummaryCard.IsVisible = appointment is not null;
        AppointmentLabel.Text = appointment is null
            ? string.Empty
            : $"{appointment.Code} · {appointment.ProfessionalName} · {AbidjanTime.ToLocal(appointment.Start).ToString("f", culture)}";
        AmountLabel.Text = appointment?.OnlineAmountXof is { } amount
            ? string.Format(culture, localizer.Get(
                !_viewModel.IsAmountDue ? "payment.amount" : appointment.OnlineAmountKind == OnlineAmountKinds.Deposit ? "payment.amount_deposit" : "payment.amount_full"), amount)
            : string.Empty;
        PhoneLabel.Text = _viewModel.Payment?.PayerPhoneMasked is { Length: > 0 } masked
            ? string.Format(culture, localizer.Get("payment.masked_phone"), masked)
            : string.Empty;
        PhoneLabel.IsVisible = PhoneLabel.Text.Length > 0;
        CountdownLabel.Text = _viewModel.RemainingSeconds is { } seconds
            ? string.Format(culture, localizer.Get("payment.remaining"), TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss", CultureInfo.InvariantCulture))
            : string.Empty;
        CountdownLabel.IsVisible = CountdownLabel.Text.Length > 0;

        var stateKey = _viewModel.State switch
        {
            PaymentScreenState.Waiting => "payment.waiting",
            PaymentScreenState.Received => "payment.received",
            PaymentScreenState.Confirmed => "payment.confirmed",
            PaymentScreenState.LatePaid => "payment.late_paid",
            PaymentScreenState.Expired when _viewModel.Payment?.Status == PaymentStatuses.Refunded => "payment.expired_refunded",
            PaymentScreenState.Expired => "payment.expired",
            PaymentScreenState.Closed => "payment.closed",
            _ => null,
        };
        StateLabel.Text = stateKey is null ? string.Empty : localizer.Get(stateKey);
        StateLabel.IsVisible = stateKey is not null;
        StateBorder.IsVisible = stateKey is not null || _viewModel.IsOffline;

        Form.IsVisible = _viewModel.State == PaymentScreenState.Ready;
        FailureLabel.Text = _viewModel.FailureKey.Length > 0
            ? string.Format(culture, localizer.Get("payment.last_failure"), localizer.Get(_viewModel.FailureKey))
            : string.Empty;
        FailureLabel.IsVisible = FailureLabel.Text.Length > 0;
        CardHint.IsVisible = _viewModel.SelectedChannel == PaymentChannels.Card;
        foreach (var button in ChannelChoices.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<SelectionButton>()))
        {
            button.IsChosen = button.ClassId == _viewModel.SelectedChannel;
        }
    }

    private async void OnPayClicked(object? sender, EventArgs e) => await _viewModel.PayAsync();

    private async void OnOpenPageClicked(object? sender, EventArgs e) => await _viewModel.OpenPaymentPageAsync();

    private async void OnSeeAppointmentClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync($"../appointment?appointmentId={AppointmentRef}");
}
