using System.Globalization;
using System.Resources;
using Healthy.Mobile.Core.Api;

namespace Healthy.Mobile.Core.Localization;

/// <summary>Sources de ressources partagées par les deux applications.</summary>
public static class LocalizerSources
{
    /// <summary>Messages des codes d'erreur stables (clés <c>errors.&lt;code&gt;</c>, mêmes textes que le catalogue web).</summary>
    public static ResourceManager Errors { get; } = new("Healthy.Mobile.Core.Localization.ErrorMessages", typeof(LocalizerSources).Assembly);

    /// <summary>Textes communs de l'interface (onglets, paramètres, langues).</summary>
    public static ResourceManager Strings { get; } = new("Healthy.Mobile.Core.Localization.CoreStrings", typeof(LocalizerSources).Assembly);
}

/// <summary>Traduit une clé en cherchant dans une liste de sources, dans l'ordre ; une clé introuvable est renvoyée telle quelle.</summary>
public sealed class Localizer
{
    private readonly ResourceManager[] _sources;

    /// <summary>Crée un traducteur sur les sources données (l'application ajoute les siennes en tête).</summary>
    public Localizer(params ResourceManager[] sources)
    {
        _sources = sources;
    }

    /// <summary>Traducteur qui ne connaît que les ressources partagées de Core.</summary>
    public static Localizer CreateDefault() => new(LocalizerSources.Errors, LocalizerSources.Strings);

    /// <summary>Traduction de la clé dans la culture donnée ; langue neutre (français) pour une culture non prise en charge.</summary>
    public string Get(string key, CultureInfo? culture = null)
    {
        var target = culture ?? CultureInfo.CurrentUICulture;
        foreach (var source in _sources)
        {
            var value = source.GetString(key, target);
            if (value is not null)
            {
                return value;
            }
        }

        return key;
    }

    /// <summary>Message d'un problème : par son code (<c>errors.&lt;code&gt;</c>), sinon par le code générique de son statut.</summary>
    public string ErrorMessage(ApiProblem problem, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var byCode = $"errors.{problem.Code}";
        var message = Get(byCode, culture);
        if (message != byCode)
        {
            return message;
        }

        return Get($"errors.{ApiProblemReader.GenericCodeFor(problem.Status)}", culture);
    }
}
