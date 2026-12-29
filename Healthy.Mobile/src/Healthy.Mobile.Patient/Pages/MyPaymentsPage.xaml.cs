using System.Globalization;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Mes paiements (US-063) : par date, numéro masqué ; chaque ligne ouvre le rendez-vous.</summary>
public partial class MyPaymentsPage : ContentPage
{
    private readonly MyPaymentsViewModel _viewModel;

    public MyPaymentsPage(MyPaymentsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.Items.CollectionChanged += (_, _) => Build();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private void Build()
    {
        var culture = CultureInfo.CurrentUICulture;
        var localizer = UiLocalizer.Current;
        List.Children.Clear();
        foreach (var card in _viewModel.Items)
        {
            var payment = card.Payment;
            var lines = new List<string>
            {
                $"{card.DateLabel} · {payment.AppointmentCode}",
                $"{payment.AmountXof.ToString("N0", culture)} FCFA · {localizer.Get(card.ChannelKey)}",
                localizer.Get(card.StatusKey),
            };
            if (card.HasPhone)
            {
                lines.Add(string.Format(culture, localizer.Get("payment.masked_phone"), payment.PayerPhoneMasked));
            }

            if (card.HasRefund)
            {
                lines.Add(string.Format(culture, localizer.Get("payments.refunded"), payment.RefundedAmountXof));
            }

            var button = new Button { Text = localizer.Get("payment.see_appointment"), AutomationId = "OpenPaymentAppointmentButton" };
            button.SetDynamicResource(StyleProperty, "HySecondaryButton");
            button.Clicked += async (_, _) => await Shell.Current.GoToAsync($"appointment?appointmentId={payment.AppointmentId}");
            var text = new Label { Text = string.Join('\n', lines), AutomationId = "PaymentRow" };
            text.SetDynamicResource(StyleProperty, "HyBody");
            var content = new VerticalStackLayout { Spacing = 8, Children = { text, button } };
            var border = new Border { Padding = 12, Content = content };
            border.SetDynamicResource(StyleProperty, "HyCard");
            List.Children.Add(border);
        }
    }
}
