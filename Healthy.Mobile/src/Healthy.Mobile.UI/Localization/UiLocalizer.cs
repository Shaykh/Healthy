using Healthy.Mobile.Core.Localization;

namespace Healthy.Mobile.UI.Localization;

/// <summary>Accès statique au traducteur pour les extensions de balisage XAML (renseigné au démarrage par <c>UseHealthyMobileUi</c>).</summary>
public static class UiLocalizer
{
    /// <summary>Traducteur courant ; seules les ressources de Core tant que l'application n'a pas démarré.</summary>
    public static Localizer Current { get; set; } = Localizer.CreateDefault();
}
