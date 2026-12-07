using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.UI;

/// <summary>
/// Base des deux applications : porte les ressources de la charte (voir <c>HealthyApplication.xaml</c>) et reconstruit la coque après un changement de langue
/// (les textes sont résolus à la construction des pages).
/// </summary>
public abstract partial class HealthyApplication : Application
{
    protected HealthyApplication(SettingsViewModel settings)
    {
        InitializeComponent();
        settings.LanguageChanged += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Windows.Count > 0)
            {
                Windows[0].Page = CreateShell();
            }
        });
    }

    /// <summary>Construit la coque de l'application (onglets Accueil et Paramètres).</summary>
    protected abstract Shell CreateShell();

    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState) => new(CreateShell());
}
