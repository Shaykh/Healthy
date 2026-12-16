using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Fin d'inscription : profil, puis consentements initiaux (US-001 c4, RG-009) ; <c>step=consents</c> reprend une inscription interrompue.</summary>
[QueryProperty(nameof(Step), "step")]
public partial class OnboardingPage : ContentPage
{
    private readonly OnboardingViewModel _viewModel;

    public OnboardingPage(OnboardingViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    /// <summary>Étape de reprise (<c>consents</c> : le profil existe déjà), reçue de la redirection.</summary>
    public string? Step { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (string.Equals(Step, "consents", StringComparison.Ordinal) && _viewModel.IsProfileStep)
        {
            await _viewModel.ResumeAtConsentsAsync();
        }
    }

    private async void OnDoneClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");
}
