using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Proches du patient : liste, ajout, modification, retrait et second responsable (US-004).</summary>
public partial class DependentsPage : ContentPage, IQueryAttributable
{
    private readonly DependentsViewModel _viewModel;
    private readonly RegistrationGate _gate;

    public DependentsPage(DependentsViewModel viewModel, RegistrationGate gate)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _gate = gate;
        BindingContext = viewModel;
        BirthDatePicker.MaximumDate = DateTime.Today;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (await RegistrationRedirect.GoIfIncompleteAsync(_gate))
        {
            return;
        }

        var requested = _viewModel.RequestedDependentId is not null;
        await _viewModel.LoadAsync();
        if (requested && (_viewModel.IsFormVisible || _viewModel.IsDetailVisible))
        {
            await Scroll.ScrollToAsync(_viewModel.IsFormVisible ? FormCard : DetailCard, ScrollToPosition.Start, false);
        }
    }

    /// <inheritdoc />
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("dependentId", out var value) && value is Guid id)
        {
            _viewModel.RequestedDependentId = id;
        }
    }

    private static DependentItem? ItemOf(object? sender) => (sender as BindableObject)?.BindingContext as DependentItem;

    private void OnEditClicked(object? sender, EventArgs e) => _viewModel.EditCommand.Execute(ItemOf(sender));

    private void OnGuardianClicked(object? sender, EventArgs e) => _viewModel.ShowGuardianFormCommand.Execute(ItemOf(sender));

    private void OnDetailClicked(object? sender, EventArgs e) => _viewModel.ShowDetailCommand.Execute(ItemOf(sender));

    private void OnRemoveClicked(object? sender, EventArgs e) => _viewModel.RequestRemovalCommand.Execute(ItemOf(sender));

    private async void OnConsentsClicked(object? sender, EventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            await Shell.Current.GoToAsync($"consents?patientId={item.Id}&readOnly={(!item.CanEdit).ToString().ToLowerInvariant()}");
        }
    }
}
