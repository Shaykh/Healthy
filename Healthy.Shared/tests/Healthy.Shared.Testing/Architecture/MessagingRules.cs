using System.Reflection;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using NetArchTest.Rules;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Règles de messagerie : outbox obligatoire (5.A.4) et absence de MediatR (5.A.7, activée en fin d'itération 05).
/// </summary>
public static class MessagingRules
{
    private static readonly string MessagePublisher = typeof(IMessagePublisher).FullName!;

    /// <summary>
    /// 5.A.4 : les handlers d'événements de domaine (espace de noms <c>DomainEvents.Handlers</c>, décision D6)
    /// n'utilisent pas <c>IMessagePublisher</c> mais l'outbox. Échoue si le service a des événements de domaine
    /// (<see cref="ServiceAssemblies.HasDomainEvents"/>) et qu'aucun type n'est trouvé dans l'espace de noms.
    /// Contrôle de placement : un type de l'assembly Application qui implémente une interface de handler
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

    /// <summary>
    /// 9.M.1 (itération 09, D6) : tout type d'événement d'intégration (classe concrète dérivée de <see cref="IntegrationEvent"/>) porte
    /// <see cref="EventClassificationAttribute"/>. Une classification oubliée doit casser la CI, pas se découvrir en production.
    /// </summary>
    /// <param name="assemblies">Assemblies à contrôler.</param>
    /// <param name="requireAtLeastOneEvent">Si vrai, échoue quand aucun type d'événement n'est trouvé (la règle ne vérifierait rien) ; faux pour un service, qui ne définit pas ses événements.</param>
    public static ArchitectureRuleResult IntegrationEventsAreClassified(IEnumerable<Assembly> assemblies, bool requireAtLeastOneEvent = false)
    {
        var failures = new List<string>();
        var eventTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t))
            .ToList();

        if (requireAtLeastOneEvent && eventTypes.Count == 0)
            failures.Add("No integration event type found: the rule would verify nothing.");

        failures.AddRange(eventTypes
            .Where(t => !Attribute.IsDefined(t, typeof(EventClassificationAttribute), inherit: false))
            .Select(t => $"{t.FullName} derives from IntegrationEvent without [EventClassification]"));
        return ArchitectureRuleResult.Of("9.M.1", failures);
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
