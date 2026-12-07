using Healthy.Mobile.Pro.Resources.Strings;
using Healthy.Mobile.UI.Hosting;

namespace Healthy.Mobile.Pro;

/// <summary>Point d'entrée MAUI de l'application Pro.</summary>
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
