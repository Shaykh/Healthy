using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Détail d'un rendez-vous (US-035, US-036, US-038) : annulation, déplacement, calendrier, partage de la fiche.</summary>
[QueryProperty(nameof(AppointmentRef), "appointmentId")]
public partial class AppointmentPage : ContentPage
{
    private readonly AppointmentDetailViewModel _viewModel;

    public AppointmentPage(AppointmentDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            // Sort de l'argent affiché avant la confirmation de l'annulation (RG-036).
            var notice = viewModel.CancellationNoticeKey;
            CancellationNoticeLabel.IsVisible = notice.Length > 0;
            CancellationNoticeLabel.Text = notice.Length > 0
                ? string.Format(CultureInfo.CurrentUICulture, UiLocalizer.Current.Get(notice), viewModel.CancellationNoticeAmount)
                : string.Empty;

            if (e.PropertyName == nameof(AppointmentDetailViewModel.CachedAt))
            {
                CachedLabel.Text = viewModel.CachedAt is { } savedAt
                    ? string.Format(CultureInfo.CurrentUICulture, UiLocalizer.Current.Get("appointments.data_of"), AbidjanTime.ToLocal(savedAt).ToString("g", CultureInfo.CurrentUICulture))
                    : string.Empty;
            }
        };
    }

    /// <summary>Identifiant du rendez-vous (paramètre de navigation <c>appointmentId</c>).</summary>
    public string? AppointmentRef { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(AppointmentRef, out var id))
        {
            await _viewModel.LoadAsync(id);
        }
    }

    private async void OnPayClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync($"payment?appointmentId={AppointmentRef}");

    private async void OnCalendarClicked(object? sender, EventArgs e) => await _viewModel.AddToCalendarAsync(UiLocalizer.Current.Get("appointments.calendar_title"));

    private async void OnShareClicked(object? sender, EventArgs e) => await _viewModel.ShareAsync();

    private async void OnRescheduleClicked(object? sender, EventArgs e)
    {
        if (_viewModel.AskReschedule())
        {
            await Shell.Current.GoToAsync($"reschedule?appointmentId={AppointmentRef}");
        }
    }

    private void OnCancelClicked(object? sender, EventArgs e) => _viewModel.AskCancel();

    private async void OnConfirmCancelClicked(object? sender, EventArgs e) => await _viewModel.ConfirmCancelAsync();

    private void OnAbandonClicked(object? sender, EventArgs e) => _viewModel.Abandon();
}
