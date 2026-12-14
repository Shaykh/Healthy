using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Proches du patient : liste, ajout, modification, retrait et second responsable (US-004).</summary>
public partial class DependentsPage : ContentPage
{
    private readonly DependentsViewModel _viewModel;

    public DependentsPage(DependentsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        BirthDatePicker.MaximumDate = DateTime.Today;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private static DependentItem? ItemOf(object? sender) => (sender as BindableObject)?.BindingContext as DependentItem;

    private void OnEditClicked(object? sender, EventArgs e) => _viewModel.EditCommand.Execute(ItemOf(sender));

    private void OnGuardianClicked(object? sender, EventArgs e) => _viewModel.ShowGuardianFormCommand.Execute(ItemOf(sender));

    private void OnRemoveClicked(object? sender, EventArgs e) => _viewModel.RequestRemovalCommand.Execute(ItemOf(sender));

    private async void OnConsentsClicked(object? sender, EventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            await Shell.Current.GoToAsync($"consents?patientId={item.Id}&readOnly={(!item.CanEdit).ToString().ToLowerInvariant()}");
        }
    }
}
