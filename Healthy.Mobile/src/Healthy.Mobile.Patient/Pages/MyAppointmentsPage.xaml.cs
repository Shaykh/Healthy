using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Mes rendez-vous (US-034) : à venir et passés par personne ; hors connexion, les prochains, datés.</summary>
public partial class MyAppointmentsPage : ContentPage
{
    private readonly MyAppointmentsViewModel _viewModel;

    public MyAppointmentsPage(MyAppointmentsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MyAppointmentsViewModel.CachedAt))
            {
                CachedLabel.Text = viewModel.CachedAt is { } savedAt
                    ? string.Format(CultureInfo.CurrentUICulture, UiLocalizer.Current.Get("appointments.data_of"), AbidjanTime.ToLocal(savedAt).ToString("g", CultureInfo.CurrentUICulture))
                    : string.Empty;
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnOpenClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is AppointmentCardModel card)
        {
            await Shell.Current.GoToAsync($"appointment?appointmentId={card.Appointment.Id}");
        }
    }
}
