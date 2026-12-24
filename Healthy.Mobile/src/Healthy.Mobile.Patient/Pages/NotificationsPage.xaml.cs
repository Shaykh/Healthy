using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Mes notifications (US-045) ; une notification ouvre le rendez-vous ou l'offre qu'elle annonce.</summary>
public partial class NotificationsPage : ContentPage
{
    private readonly NotificationsViewModel _viewModel;

    public NotificationsPage(NotificationsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnOpenClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is NotificationItem item && await _viewModel.OpenAsync(item) is { } target)
        {
            await Shell.Current.GoToAsync(target.OfferId is { } offer ? $"offer?offerId={offer}" : $"appointment?appointmentId={target.AppointmentId}");
        }
    }
}
