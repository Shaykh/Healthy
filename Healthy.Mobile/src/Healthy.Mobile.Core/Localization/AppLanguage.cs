using System.Globalization;

namespace Healthy.Mobile.Core.Localization;

/// <summary>Langues de l'application : français par défaut (langue neutre des ressources), anglais en second.</summary>
public static class AppLanguage
{
    /// <summary>Langue par défaut.</summary>
    public const string Default = "fr";

    /// <summary>Langues prises en charge.</summary>
    public static IReadOnlyList<string> Supported { get; } = ["fr", "en"];

    /// <summary>Indique si le code de langue (deux lettres) est pris en charge.</summary>
    public static bool IsSupported(string? language) => language is not null && Supported.Contains(language);

    /// <summary>Ramène un code de culture (<c>en-US</c>, <c>EN</c>…) à une langue prise en charge, sinon à la langue par défaut.</summary>
    public static string Normalize(string? language)
    {
        var code = language?.Split('-', '_')[0].ToLowerInvariant();
        return IsSupported(code) ? code! : Default;
    }

    /// <summary>Applique la langue à la culture de l'interface pour tous les fils.</summary>
    public static void Apply(string language)
    {
        var culture = new CultureInfo(Normalize(language));
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
    }
}
