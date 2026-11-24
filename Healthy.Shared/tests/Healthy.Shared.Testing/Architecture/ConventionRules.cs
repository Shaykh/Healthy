using System.Reflection;
using System.Runtime.CompilerServices;
using FluentValidation;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Conventions de la couche Application (5.A.5 et 5.A.6), écrites par réflexion : NetArchTest ne sait pas exprimer
/// « il existe un type associé » ni reconnaître une interface générique ouverte. Les types générés par le compilateur
/// et les types imbriqués sont exclus (décision D7).
/// </summary>
public static class ConventionRules
{
    /// <summary>
    /// 5.A.5 : chaque commande et requête concrète de l'assembly Application a un <c>AbstractValidator&lt;T&gt;</c>.
    /// Échoue si aucune commande ou requête n'est trouvée (non-vacuité, D5).
    /// </summary>
    public static ArchitectureRuleResult EveryCommandAndQueryHasValidator(ServiceAssemblies service, CqrsConventions conventions)
    {
        var types = ApplicationTypes(service);
        var requests = types
            .Where(t => !t.IsAbstract && !t.IsInterface && CqrsConventions.Implements(t, conventions.RequestInterfaces))
            .ToList();
        if (requests.Count == 0)
        {
            return ArchitectureRuleResult.Of("5.A.5",
                [$"No command or query found in '{service.ApplicationNamespace}': the rule would verify nothing."]);
        }

        var validated = types.Select(ValidatedType).Where(t => t is not null).ToHashSet();
        return ArchitectureRuleResult.Of("5.A.5",
            requests.Where(r => !validated.Contains(r)).Select(r => $"{r.FullName} has no AbstractValidator<{r.Name}>"));
    }

    /// <summary>
    /// 5.A.6 : les gestionnaires sont <c>sealed</c> et suffixés <c>CommandHandler</c> / <c>QueryHandler</c> selon leur
    /// nature ; les validateurs sont suffixés <c>Validator</c>. Échoue si aucun gestionnaire n'est trouvé (non-vacuité, D5).
    /// </summary>
    public static ArchitectureRuleResult HandlersAndValidatorsFollowConventions(ServiceAssemblies service, CqrsConventions conventions)
    {
        var types = ApplicationTypes(service);
        var handlers = types
            .Where(t => !t.IsAbstract && !t.IsInterface && CqrsConventions.Implements(t, conventions.HandlerInterfaces))
            .ToList();
        if (handlers.Count == 0)
        {
            return ArchitectureRuleResult.Of("5.A.6",
                [$"No handler found in '{service.ApplicationNamespace}': the rule would verify nothing."]);
        }

        var failures = new List<string>();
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

    private static List<Type> ApplicationTypes(ServiceAssemblies service) =>
        service.Application.GetTypes()
            .Where(t => t.Namespace is not null
                        && t.Namespace.StartsWith(service.ApplicationNamespace, StringComparison.Ordinal)
                        && !t.IsNested
                        && t.GetCustomAttribute<CompilerGeneratedAttribute>() is null)
            .ToList();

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
