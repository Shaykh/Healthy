using Healthy.Mobile.Patient.Resources.Strings;
using Healthy.Mobile.UI.Hosting;

namespace Healthy.Mobile.Patient;

/// <summary>Point d'entrée MAUI de l'application Patient.</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseHealthyDesignSystem()
            .UseHealthyMobileUi(AppStrings.ResourceManager);

        return builder.Build();
    }
}
