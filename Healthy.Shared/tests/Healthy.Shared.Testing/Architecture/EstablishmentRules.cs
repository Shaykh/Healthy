using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Règles d'architecture de l'isolation par établissement (itération 09, D11 et D12) : le marqueur <see cref="IEstablishmentScoped"/>
/// est obligatoire pour toute entité qui porte un <c>EstablishmentId</c>, et le filtre global ne se contourne pas.
/// </summary>
public static partial class EstablishmentRules
{
    private const string IgnoreQueryFiltersMethod = "IgnoreQueryFilters";
    private const string EfQueryableExtensions = "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions";

    /// <summary>
    /// 9.E.1 : toute entité (classe concrète, hors types imbriqués privés et types générés par le compilateur) qui expose une propriété
    /// <c>EstablishmentId</c> implémente <see cref="IEstablishmentScoped"/>, sans quoi ni le filtre global ni la politique RLS ne la protégeraient.
    /// Les événements d'intégration (<see cref="IntegrationEvent"/>) sont exclus : leur <c>EstablishmentId</c> est un champ d'enveloppe, non une entité.
    /// La règle ne cherche pas de type : une assembly sans entité à établissement la satisfait ; la preuve qu'elle détecte une violation est
    /// portée par les tests de la règle (types fautifs de <c>Healthy.Shared.ArchitectureTests</c>).
    /// </summary>
    /// <param name="assemblies">Assemblies à vérifier (Domain, et Infrastructure pour un service).</param>
    /// <param name="exceptions">Noms complets de types exemptés ; liste explicite, vide au départ.</param>
    public static ArchitectureRuleResult EntitiesWithEstablishmentIdAreScoped(IEnumerable<Assembly> assemblies, IReadOnlyCollection<string>? exceptions = null)
    {
        var allowed = exceptions ?? [];
        var failures = new List<string>();
        foreach (var assembly in assemblies)
        {
            foreach (var type in assembly.GetTypes())
            {
                if (!type.IsClass || type.IsAbstract || type.IsNestedPrivate || type.GetCustomAttribute<CompilerGeneratedAttribute>() is not null)
                    continue;
                // Un événement d'intégration (enveloppe v2, D7) porte un EstablishmentId de contexte : c'est un message, pas une entité persistée.
                if (typeof(IntegrationEvent).IsAssignableFrom(type))
                    continue;
                if (type.GetProperty(nameof(IEstablishmentScoped.EstablishmentId), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) is null)
                    continue;
                if (typeof(IEstablishmentScoped).IsAssignableFrom(type) || allowed.Contains(type.FullName ?? type.Name))
                    continue;

                failures.Add($"{type.FullName} exposes EstablishmentId but does not implement IEstablishmentScoped");
            }
        }

        return ArchitectureRuleResult.Of("9.E.1", failures);
    }

    /// <summary>
    /// 9.E.2 (D12) : aucun corps de méthode n'appelle <c>EntityFrameworkQueryableExtensions.IgnoreQueryFilters()</c> en dehors de la liste d'autorisation.
    /// NetArchTest ne voit que les dépendances entre types (cette classe d'extensions sert partout : <c>ToListAsync</c>…) : la règle lit donc les
    /// instructions IL des méthodes avec Mono.Cecil. Les méthodes asynchrones et les lambdas sont rattachées à la méthode qui les déclare.
    /// </summary>
    /// <param name="assemblies">Assemblies à analyser (le code de production, pas les tests).</param>
    /// <param name="allowList">
    /// Appelants autorisés : <c>Namespace.Type</c> (toutes les méthodes du type) ou <c>Namespace.Type.Method</c>. Vide au départ ; une entrée
    /// est une dette, à justifier là où la règle est appelée.
    /// </param>
    public static ArchitectureRuleResult NoIgnoreQueryFiltersCall(IEnumerable<Assembly> assemblies, IReadOnlyCollection<string>? allowList = null)
    {
        var allowed = allowList ?? [];
        var failures = new List<string>();
        foreach (var assembly in assemblies)
        {
            foreach (var caller in FindIgnoreQueryFiltersCallers(assembly.Location))
            {
                if (allowed.Contains(caller.Type) || allowed.Contains($"{caller.Type}.{caller.Method}"))
                    continue;
                failures.Add($"{caller.Type}.{caller.Method} calls IgnoreQueryFilters(), which bypasses the establishment filter");
            }
        }

        return ArchitectureRuleResult.Of("9.E.2", failures);
    }

    /// <summary>Appelants (type englobant de premier niveau, méthode d'origine) de <c>IgnoreQueryFilters()</c> dans l'assembly.</summary>
    internal static IReadOnlyList<(string Type, string Method)> FindIgnoreQueryFiltersCallers(string assemblyPath)
    {
        using var module = ModuleDefinition.ReadModule(assemblyPath);
        var callers = new HashSet<(string Type, string Method)>();
        foreach (var type in module.GetTypes())
        {
            foreach (var method in type.Methods.Where(m => m.HasBody))
            {
                var calls = method.Body.Instructions.Any(i =>
                    (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt)
                    && i.Operand is MethodReference { Name: IgnoreQueryFiltersMethod } reference
                    && reference.DeclaringType.FullName == EfQueryableExtensions);
                if (calls)
                    callers.Add(Resolve(method));
            }
        }

        return callers.OrderBy(c => c.Type, StringComparer.Ordinal).ThenBy(c => c.Method, StringComparer.Ordinal).ToList();
    }

    /// <summary>Remonte d'une machine à états ou d'une fermeture générée par le compilateur à la méthode et au type que le développeur a écrits.</summary>
    private static (string Type, string Method) Resolve(MethodDefinition method)
    {
        var topLevel = method.DeclaringType;
        while (topLevel.DeclaringType is not null)
            topLevel = topLevel.DeclaringType;

        var name = method.Name;
        var stateMachine = StateMachinePattern().Match(method.DeclaringType.Name);
        if (stateMachine.Success)
        {
            name = stateMachine.Groups[1].Value;
        }
        else
        {
            var lambda = LambdaPattern().Match(method.Name);
            if (lambda.Success)
                name = lambda.Groups[1].Value;
        }

        return (topLevel.FullName.Replace('/', '+'), name);
    }

    [GeneratedRegex(@"^<(.+)>d__\d+$")]
    private static partial Regex StateMachinePattern();

    [GeneratedRegex(@"^<(.+)>b__\d+(_\d+)?$")]
    private static partial Regex LambdaPattern();
}
