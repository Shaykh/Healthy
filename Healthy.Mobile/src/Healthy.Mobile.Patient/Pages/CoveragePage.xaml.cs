using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Couverture CMU (US-028, RG-029) : prestations couvertes, reste à charge, établissements conventionnés, date de mise à jour ; informatif.</summary>
public partial class CoveragePage : ContentPage
{
    private readonly CoverageViewModel _viewModel;

    public CoveragePage(CoverageViewModel viewModel)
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

    private async void OnFindClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//search?acceptsCmu=true");
}
