using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Mes inscriptions sur liste d'attente (US-037).</summary>
public partial class WaitlistPage : ContentPage
{
    private readonly WaitlistViewModel _viewModel;

    public WaitlistPage(WaitlistViewModel viewModel)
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

    private async void OnLeaveClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is WaitlistItem item)
        {
            await _viewModel.RemoveAsync(item);
        }
    }
}
