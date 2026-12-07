using System.Resources;

namespace Healthy.Mobile.Pro.Resources.Strings;

/// <summary>Ressources propres à l'application (titre et texte d'accueil) : <c>AppStrings.resx</c> (français, neutre) et <c>AppStrings.en.resx</c>.</summary>
internal static class AppStrings
{
    public static ResourceManager ResourceManager { get; } = new("Healthy.Mobile.Pro.Resources.Strings.AppStrings", typeof(AppStrings).Assembly);
}
