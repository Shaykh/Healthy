using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Sdk;

namespace Healthy.Shared.Testing.Api;

/// <summary>
/// Contrôle que tout paramètre <c>[FromServices]</c> de toute action de contrôleur est résolvable dans le conteneur de l'API (D15, itération 05).
/// </summary>
/// <remarks>
/// Les paramètres <c>[FromServices]</c> sont résolus à la liaison des paramètres, donc à la première requête : ni le démarrage ni
/// <c>ValidateOnBuild</c> ne signalent une dépendance absente, par exemple <c>ICommandHandler&lt;X&gt;</c> (arité 1, non enregistré, D9).
/// Les contrôleurs et les actions sont énumérés par réflexion sur les assemblies fournis ; chaque type de paramètre est résolu dans une portée
/// du conteneur passé en argument (celui d'une <c>WebApplicationFactory</c> ou le conteneur construit comme dans <c>Program</c>).
/// Les actions héritées d'un contrôleur abstrait sont incluses ; les paramètres optionnels (valeur par défaut ou type annoté nullable),
/// que MVC lie à <c>null</c> sans erreur, sont exclus de la vérification et du décompte.
/// </remarks>
public static class FromServicesResolution
{
    /// <summary>
    /// Résout chaque paramètre <c>[FromServices]</c> des actions des contrôleurs des assemblies indiqués.
    /// </summary>
    /// <param name="services">Conteneur de l'API ; une portée est créée pour la vérification.</param>
    /// <param name="controllerAssemblies">Assemblies dans lesquels chercher les contrôleurs (classes concrètes dérivées de <see cref="ControllerBase"/>).</param>
    /// <param name="controllerFilter">Filtre facultatif sur les types de contrôleurs (utile aux tests du helper lui-même).</param>
    /// <returns>Le nombre de paramètres vérifiés et la liste des échecs, y compris l'échec de non-vacuité si aucun paramètre n'a été trouvé.</returns>
    public static FromServicesResolutionResult Verify(
        IServiceProvider services,
        IEnumerable<Assembly> controllerAssemblies,
        Func<Type, bool>? controllerFilter = null)
    {
        var failures = new List<string>();
        var checkedCount = 0;
        var nullability = new NullabilityInfoContext();

        using var scope = services.CreateScope();
        var controllers = controllerAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .Where(t => controllerFilter?.Invoke(t) ?? true);

        foreach (var controller in controllers)
        {
            foreach (var action in ActionsOf(controller))
            {
                foreach (var parameter in action.GetParameters().Where(p => p.GetCustomAttributes<FromServicesAttribute>().Any()))
                {
                    // Un paramètre optionnel est lié à null par MVC quand le service manque (REV-05-022) : il n'est pas vérifié.
                    if (IsOptional(parameter, nullability))
                        continue;

                    checkedCount++;
                    var label = $"{controller.Name}.{action.Name}({parameter.ParameterType.Name} {parameter.Name})";
                    try
                    {
                        if (scope.ServiceProvider.GetService(parameter.ParameterType) is null)
                            failures.Add($"{label}: service {parameter.ParameterType} is not registered.");
                    }
                    catch (Exception ex)
                    {
                        failures.Add($"{label}: resolving {parameter.ParameterType} threw {ex.GetType().Name}: {ex.Message}");
                    }
                }
            }
        }

        if (checkedCount == 0)
            failures.Add("No [FromServices] parameter was found on any controller action: the check would be vacuous.");

        return new FromServicesResolutionResult(checkedCount, failures);
    }

    /// <summary>
    /// Indique si MVC traite le paramètre comme optionnel : valeur par défaut, type valeur nullable ou type de référence
    /// annoté nullable (comportement de la liaison <c>[FromServices]</c> depuis .NET 7).
    /// </summary>
    private static bool IsOptional(ParameterInfo parameter, NullabilityInfoContext nullability) =>
        parameter.HasDefaultValue
        || Nullable.GetUnderlyingType(parameter.ParameterType) is not null
        || nullability.Create(parameter).WriteState == NullabilityState.Nullable;

    private static IEnumerable<MethodInfo> ActionsOf(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => !m.IsSpecialName
                        && m.DeclaringType is not null
                        && m.DeclaringType != typeof(ControllerBase)
                        && m.DeclaringType != typeof(object)
                        && !m.IsDefined(typeof(NonActionAttribute), inherit: true));
}

/// <summary>
/// Résultat de <see cref="FromServicesResolution.Verify"/> : paramètres vérifiés et échecs de résolution.
/// </summary>
/// <param name="ParametersChecked">Nombre de paramètres <c>[FromServices]</c> examinés.</param>
/// <param name="Failures">Échecs constatés ; vide si tout est résolvable et que la vérification n'est pas vide.</param>
public sealed record FromServicesResolutionResult(int ParametersChecked, IReadOnlyList<string> Failures)
{
    /// <summary>Vrai si aucun échec n'a été constaté.</summary>
    public bool IsSuccessful => Failures.Count == 0;

    /// <summary>Lève une exception de test listant les échecs, le cas échéant.</summary>
    /// <exception cref="XunitException">Un paramètre n'est pas résolvable, ou aucun paramètre <c>[FromServices]</c> n'a été trouvé.</exception>
    public void ThrowIfFailed()
    {
        if (!IsSuccessful)
        {
            var separator = Environment.NewLine + "- ";
            throw new XunitException($"[FromServices] resolution failed:{separator}{string.Join(separator, Failures)}");
        }
    }
}
