using System.Reflection;
using System.Runtime.CompilerServices;
using Healthy.Shared.Application.Identity;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Règles d'architecture de l'autorisation (itération 11, D9) : le contrôle ABAC se fait dans le handler, après le chargement de la ressource (guide A.4 et A.7).
/// </summary>
public static class AuthorizationRules
{
    /// <summary>
    /// 11.A.1 : <see cref="IAccessGuard"/> n'est utilisé que par des gestionnaires (types dont le nom finit par <c>Handler</c>) de la couche Application du service :
    /// un contrôleur, un dépôt ou un service d'infrastructure qui le prendrait en dépendance contournerait la règle « ABAC dans le handler ». La règle lit les
    /// paramètres de constructeur, les champs, les propriétés et les signatures de méthodes ; les types générés par le compilateur et l'implémentation de
    /// <see cref="IAccessGuard"/> sont écartés. Elle ne cherche pas de type : un service sans usage de <see cref="IAccessGuard"/> la satisfait ;
    /// la preuve qu'elle détecte une violation est portée par les types fautifs de <c>Healthy.Shared.ArchitectureTests</c>.
    /// </summary>
    /// <param name="assemblies">Assemblies à vérifier (code de production : Domain, Application, Infrastructure, Api).</param>
    /// <param name="applicationNamespace">Espace de noms de la couche Application autorisée (par exemple <c>Healthy.Patient.Application</c>).</param>
    public static ArchitectureRuleResult AccessGuardIsUsedOnlyByApplicationHandlers(IEnumerable<Assembly> assemblies, string applicationNamespace)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var failures = new List<string>();
        foreach (var type in assemblies.SelectMany(a => a.GetTypes()))
        {
            if (type.GetCustomAttribute<CompilerGeneratedAttribute>() is not null || typeof(IAccessGuard).IsAssignableFrom(type) || type == typeof(IAccessGuard))
                continue;

            var usesGuard =
                type.GetConstructors(all).Any(c => c.GetParameters().Any(p => IsGuard(p.ParameterType)))
                || type.GetFields(all).Any(f => IsGuard(f.FieldType))
                || type.GetProperties(all).Any(p => IsGuard(p.PropertyType))
                || type.GetMethods(all).Any(m => IsGuard(m.ReturnType) || m.GetParameters().Any(p => IsGuard(p.ParameterType)));
            if (!usesGuard)
                continue;

            var inApplication = (type.Namespace ?? string.Empty).StartsWith(applicationNamespace, StringComparison.Ordinal);
            if (!inApplication || !type.Name.EndsWith("Handler", StringComparison.Ordinal))
                failures.Add($"{type.FullName} uses IAccessGuard but is not an Application handler ({applicationNamespace}.*Handler)");
        }

        return ArchitectureRuleResult.Of("11.A.1", failures);
    }

    private static bool IsGuard(Type type) => type == typeof(IAccessGuard);
}
