using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Localization;

namespace Healthy.Mobile.Core.Patients;

/// <summary>Clé de ressource du message d'un problème (<c>errors.&lt;code&gt;</c>, sinon le code générique du statut), à traduire par la page.</summary>
public static class ErrorKeys
{
    /// <summary>Clé du message du problème ; jamais le texte du serveur.</summary>
    public static string For(ApiProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var byCode = $"errors.{problem.Code}";
        return LocalizerSources.Errors.GetString(byCode, System.Globalization.CultureInfo.InvariantCulture) is not null
            ? byCode
            : $"errors.{ApiProblemReader.GenericCodeFor(problem.Status)}";
    }
}
