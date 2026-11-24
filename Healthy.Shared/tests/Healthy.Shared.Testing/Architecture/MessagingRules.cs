using System.Reflection;
using Healthy.Shared.Application.Common;
using NetArchTest.Rules;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Règles de messagerie : outbox obligatoire (5.A.4) et absence de MediatR (5.A.7, activée en fin d'itération 05).
/// </summary>
public static class MessagingRules
{
    private static readonly string MessagePublisher = typeof(IMessagePublisher).FullName!;

    /// <summary>
    /// 5.A.4 : les gestionnaires d'événements de domaine (espace de noms <c>DomainEvents.Handlers</c>, décision D6)
    /// n'utilisent pas <c>IMessagePublisher</c> mais l'outbox. Échoue si le service a des événements de domaine
    /// (<see cref="ServiceAssemblies.HasDomainEvents"/>) et qu'aucun type n'est trouvé dans l'espace de noms.
    /// Contrôle de placement : un type de l'assembly Application qui implémente une interface de gestionnaire
    /// d'événement de domaine (<see cref="CqrsConventions.DomainEventHandlerInterfaces"/>) hors de cet espace de noms
    /// échapperait à la règle, il est donc signalé.
    /// </summary>
    /// <param name="service">Service vérifié.</param>
    /// <param name="conventions">Interfaces CQRS ; par défaut <see cref="CqrsConventions.Default"/>.</param>
    public static ArchitectureRuleResult DomainEventHandlersUseOutbox(ServiceAssemblies service, CqrsConventions? conventions = null)
    {
        var failures = new List<string>();
        failures.AddRange(service.Application.GetTypes()
            .Where(t => t.Namespace is not null
                        && t.Namespace.StartsWith(service.ApplicationNamespace, StringComparison.Ordinal)
                        && !t.Namespace.StartsWith(service.DomainEventHandlersNamespace, StringComparison.Ordinal)
                        && !t.IsAbstract && !t.IsInterface
                        && CqrsConventions.Implements(t, (conventions ?? CqrsConventions.Default).DomainEventHandlerInterfaces))
            .Select(t => $"{t.FullName} is a domain event handler outside '{service.DomainEventHandlersNamespace}'; the outbox rule would not see it"));

        var types = Types.InAssembly(service.Application).That().ResideInNamespaceStartingWith(service.DomainEventHandlersNamespace);
        if (!types.GetTypes().Any())
        {
            if (service.HasDomainEvents)
                failures.Add($"No type found in namespace '{service.DomainEventHandlersNamespace}': the rule would verify nothing.");
            return ArchitectureRuleResult.Of("5.A.4", failures);
        }

        var result = types.ShouldNot().HaveDependencyOn(MessagePublisher).GetResult();
        failures.AddRange((result.FailingTypeNames ?? [])
            .Select(t => $"{t} depends on IMessagePublisher; domain event handlers must write through IOutboxWriter"));
        return ArchitectureRuleResult.Of("5.A.4", failures);
    }

    /// <summary>5.A.7 : aucune des assemblies ne dépend de <c>MediatR</c> (à activer après la migration de l'itération 05).</summary>
    public static ArchitectureRuleResult NoMediatRDependency(params Assembly[] assemblies)
    {
        var failures = new List<string>();
        foreach (var assembly in assemblies)
        {
            var types = Types.InAssembly(assembly);
            if (!types.GetTypes().Any())
            {
                failures.Add($"No type found in {assembly.GetName().Name}: the rule would verify nothing.");
                continue;
            }

            var result = types.ShouldNot().HaveDependencyOn("MediatR").GetResult();
            failures.AddRange((result.FailingTypeNames ?? []).Select(t => $"{t} depends on MediatR"));
        }

        return ArchitectureRuleResult.Of("5.A.7", failures);
    }
}
