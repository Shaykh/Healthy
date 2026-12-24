using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Déplacement d'un rendez-vous (US-036) : créneaux du même praticien, même acte, même établissement.</summary>
[QueryProperty(nameof(AppointmentRef), "appointmentId")]
public partial class ReschedulePage : ContentPage
{
    private readonly RescheduleViewModel _viewModel;
    private bool _loaded;

    public ReschedulePage(RescheduleViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.Slots.Days.CollectionChanged += (_, _) => Picker.Days = viewModel.Slots.Days.ToList();
        viewModel.AlternativeDays.CollectionChanged += (_, _) => Alternatives.Days = viewModel.AlternativeDays.ToList();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RescheduleViewModel.ChosenSlot))
            {
                ChosenLabel.Text = viewModel.ChosenSlot is { } slot ? AbidjanTime.ToLocal(slot.Start).ToString("f", CultureInfo.CurrentUICulture) : string.Empty;
                Picker.SelectedSlot = viewModel.ChosenSlot;
            }
        };
    }

    /// <summary>Identifiant du rendez-vous à déplacer.</summary>
    public string? AppointmentRef { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded && Guid.TryParse(AppointmentRef, out var id))
        {
            _loaded = true;
            await _viewModel.LoadAsync(id);
        }
    }

    private void OnSlotSelected(object? sender, SlotModel slot) => _viewModel.Choose(slot);

    private async void OnPreviousClicked(object? sender, EventArgs e) => await _viewModel.Slots.MoveWindowAsync(-1);

    private async void OnNextClicked(object? sender, EventArgs e) => await _viewModel.Slots.MoveWindowAsync(1);

    private async void OnConfirmClicked(object? sender, EventArgs e) => await _viewModel.ConfirmAsync();
}
