using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.UI.Pages;

/// <summary>Paramètres : version de l'application et langue.</summary>
public partial class SettingsPage : ContentPage
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
