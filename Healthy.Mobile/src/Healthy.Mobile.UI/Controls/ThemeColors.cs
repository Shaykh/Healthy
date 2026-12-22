namespace Healthy.Mobile.UI.Controls;

/// <summary>Couleurs de la charte lues dans les ressources de l'application par rôle (<c>Hy&lt;Rôle&gt;Light</c> et <c>Hy&lt;Rôle&gt;Dark</c>) : jamais une couleur en dur (ADR 0003).</summary>
internal static class ThemeColors
{
    /// <summary>Applique un rôle de couleur de la charte (clair et sombre) à une propriété d'un élément.</summary>
    public static void Bind(VisualElement element, BindableProperty property, string role)
    {
        var resources = Application.Current?.Resources;
        if (resources is not null && resources.TryGetValue(role + "Light", out var light) && resources.TryGetValue(role + "Dark", out var dark)
            && light is Color lightColor && dark is Color darkColor)
        {
            element.SetAppThemeColor(property, lightColor, darkColor);
        }
    }

    /// <summary>Applique un rôle de couleur de la charte (clair et sombre) à une propriété de type pinceau (<c>Border.Stroke</c>).</summary>
    public static void BindBrush(VisualElement element, BindableProperty property, string role)
    {
        var resources = Application.Current?.Resources;
        if (resources is not null && resources.TryGetValue(role + "Light", out var light) && resources.TryGetValue(role + "Dark", out var dark)
            && light is Color lightColor && dark is Color darkColor)
        {
            element.SetAppTheme<Brush>(property, new SolidColorBrush(lightColor), new SolidColorBrush(darkColor));
        }
    }

    /// <summary>Style de la charte (<c>HyBody</c>…), ou <see langword="null"/> s'il est absent.</summary>
    public static Style? StyleOf(string key) =>
        Application.Current?.Resources is { } resources && resources.TryGetValue(key, out var style) ? style as Style : null;

    /// <summary>Espacement de la charte (<c>HySpace8</c>…), ou la valeur de repli.</summary>
    public static double Space(string key, double fallback) =>
        Application.Current?.Resources is { } resources && resources.TryGetValue(key, out var value) && value is double number ? number : fallback;
}
