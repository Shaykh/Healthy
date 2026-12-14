using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Fin d'inscription : profil, puis consentements initiaux (US-001 c4, RG-009).</summary>
public partial class OnboardingPage : ContentPage
{
    public OnboardingPage(OnboardingViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    private async void OnDoneClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");
}
