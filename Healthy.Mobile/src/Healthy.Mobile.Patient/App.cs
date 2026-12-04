using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI;

namespace Healthy.Mobile.Patient;

/// <summary>Application Patient : ressources de la charte et coque à deux onglets (voir <see cref="HealthyApplication"/>).</summary>
public class App : HealthyApplication
{
    public App(SettingsViewModel settings)
        : base(settings)
    {
    }

    protected override Shell CreateShell() => new AppShell();
}
