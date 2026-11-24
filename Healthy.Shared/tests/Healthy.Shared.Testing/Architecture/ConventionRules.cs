using System.Reflection;
using System.Runtime.CompilerServices;
using FluentValidation;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Conventions de la couche Application (5.A.5 et 5.A.6), écrites par réflexion : NetArchTest ne sait pas exprimer
/// « il existe un type associé » ni reconnaître une interface générique ouverte. Les types générés par le compilateur
/// sont exclus des deux règles ; les types imbriqués sont exclus de 5.A.6 seulement (décision D7), car une commande
/// imbriquée n'est pas un faux positif pour 5.A.5.
/// </summary>
public static class ConventionRules
{
    /// <summary>
    /// 5.A.5 : chaque commande et requête concrète de l'assembly Application a un <c>AbstractValidator&lt;T&gt;</c>.
    /// Échoue si aucune commande ou requête n'est trouvée (non-vacuité, D5) et si un type concret dont le nom finit par
    /// <c>Command</c> ou <c>Query</c> n'implémente aucune interface de <see cref="CqrsConventions"/> (complétude).
    /// Les types imbriqués sont inclus.
    /// </summary>
    public static ArchitectureRuleResult EveryCommandAndQueryHasValidator(ServiceAssemblies service, CqrsConventions conventions)
    {
        var types = ApplicationTypes(service, includeNested: true);
        var requests = types
            .Where(t => !t.IsAbstract && !t.IsInterface && CqrsConventions.Implements(t, conventions.RequestInterfaces))
            .ToList();
        if (requests.Count == 0)
        {
            return ArchitectureRuleResult.Of("5.A.5",
                [$"No command or query found in '{service.ApplicationNamespace}': the rule would verify nothing."]);
        }

        var failures = new List<string>();
        failures.AddRange(UnrecognisedByName(types, conventions.RequestInterfaces,
            ("Command", "a command"), ("Query", "a query")));

        var validated = types.Select(ValidatedType).Where(t => t is not null).ToHashSet();
        failures.AddRange(requests.Where(r => !validated.Contains(r)).Select(r => $"{r.FullName} has no AbstractValidator<{r.Name}>"));
        return ArchitectureRuleResult.Of("5.A.5", failures);
    }

    /// <summary>
    /// 5.A.6 : les gestionnaires sont <c>sealed</c> et suffixés <c>CommandHandler</c> / <c>QueryHandler</c> selon leur
    /// nature ; les validateurs sont suffixés <c>Validator</c>. Échoue si aucun gestionnaire n'est trouvé (non-vacuité, D5)
    /// et si un type concret dont le nom finit par <c>CommandHandler</c> ou <c>QueryHandler</c> n'implémente aucune
    /// interface de gestionnaire de <see cref="CqrsConventions"/> (complétude).
    /// </summary>
    public static ArchitectureRuleResult HandlersAndValidatorsFollowConventions(ServiceAssemblies service, CqrsConventions conventions)
    {
        var types = ApplicationTypes(service, includeNested: false);
        var handlers = types
            .Where(t => !t.IsAbstract && !t.IsInterface && CqrsConventions.Implements(t, conventions.HandlerInterfaces))
            .ToList();
        if (handlers.Count == 0)
        {
            return ArchitectureRuleResult.Of("5.A.6",
                [$"No handler found in '{service.ApplicationNamespace}': the rule would verify nothing."]);
        }

        var failures = new List<string>();
        failures.AddRange(UnrecognisedByName(types, conventions.HandlerInterfaces,
            ("CommandHandler", "a command handler"), ("QueryHandler", "a query handler")));
        foreach (var handler in handlers)
        {
            var suffix = CqrsConventions.Implements(handler, conventions.CommandHandlerInterfaces) ? "CommandHandler" : "QueryHandler";
            if (!handler.Name.EndsWith(suffix, StringComparison.Ordinal))
                failures.Add($"{handler.FullName} must be named *{suffix}");
            if (!handler.IsSealed)
                failures.Add($"{handler.FullName} must be sealed");
        }

        failures.AddRange(types
            .Where(t => !t.IsAbstract && ValidatedType(t) is not null && !t.Name.EndsWith("Validator", StringComparison.Ordinal))
            .Select(t => $"{t.FullName} must be named *Validator"));
        return ArchitectureRuleResult.Of("5.A.6", failures);
    }

    private static List<Type> ApplicationTypes(ServiceAssemblies service, bool includeNested) =>
        service.Application.GetTypes()
            .Where(t => t.Namespace is not null
                        && t.Namespace.StartsWith(service.ApplicationNamespace, StringComparison.Ordinal)
                        && (includeNested || !t.IsNested)
                        && t.GetCustomAttribute<CompilerGeneratedAttribute>() is null)
            .ToList();

    /// <summary>
    /// Contrôle de complétude : types concrets dont le nom a l'un des suffixes mais qui n'implémentent aucune des
    /// interfaces données (par exemple une interface oubliée dans <see cref="CqrsConventions"/>).
    /// </summary>
    private static IEnumerable<string> UnrecognisedByName(
        IEnumerable<Type> types, IEnumerable<Type> interfaces, params (string Suffix, string Kind)[] suffixes)
    {
        var known = interfaces.ToList();
        foreach (var type in types.Where(t => !t.IsAbstract && !t.IsInterface && !CqrsConventions.Implements(t, known)))
        {
            foreach (var (suffix, kind) in suffixes)
            {
                if (type.Name.EndsWith(suffix, StringComparison.Ordinal))
                {
                    yield return $"{type.FullName} looks like {kind} but implements no interface declared in CqrsConventions";
                    break;
                }
            }
        }
    }

    /// <summary>Renvoie le type <c>T</c> si <paramref name="type"/> dérive de <c>AbstractValidator&lt;T&gt;</c>, sinon <c>null</c>.</summary>
    private static Type? ValidatedType(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(AbstractValidator<>))
                return current.GetGenericArguments()[0];
        }

        return null;
    }
}
