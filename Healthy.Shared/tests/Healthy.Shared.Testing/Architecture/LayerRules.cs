using System.Reflection;
using NetArchTest.Rules;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Règles de dépendance entre couches (5.A.1 à 5.A.3). Chaque règle ne vise que les types de l'espace de noms de la
/// couche concernée et échoue si cet ensemble est vide (non-vacuité).
/// </summary>
public static class LayerRules
{
    private const string SharedApplication = "Healthy.Shared.Application";
    private const string SharedInfrastructure = "Healthy.Shared.Infrastructure";
    private const string SharedWeb = "Healthy.Shared.Web";
    private const string EntityFramework = "Microsoft.EntityFrameworkCore";
    private const string MediatR = "MediatR";

    /// <summary>Espaces de noms interdits à la couche Domain d'un service (5.A.1).</summary>
    public static IReadOnlyList<string> DomainForbiddenNamespaces(ServiceAssemblies service) =>
    [
        service.ApplicationNamespace, service.InfrastructureNamespace, service.ApiNamespace,
        SharedApplication, SharedInfrastructure, SharedWeb, EntityFramework, MediatR,
    ];

    /// <summary>Espaces de noms interdits à la couche Application d'un service (5.A.2).</summary>
    public static IReadOnlyList<string> ApplicationForbiddenNamespaces(ServiceAssemblies service) =>
    [
        service.InfrastructureNamespace, service.ApiNamespace,
        SharedInfrastructure, SharedWeb, EntityFramework,
    ];

    /// <summary>Espaces de noms interdits à <c>Healthy.Shared.Domain</c>.</summary>
    public static IReadOnlyList<string> SharedDomainForbiddenNamespaces { get; } =
        [SharedApplication, SharedInfrastructure, SharedWeb, EntityFramework, MediatR];

    /// <summary>Espaces de noms interdits à <c>Healthy.Shared.Application</c>.</summary>
    public static IReadOnlyList<string> SharedApplicationForbiddenNamespaces { get; } =
        [SharedInfrastructure, SharedWeb, EntityFramework];

    /// <summary>5.A.1 : Domain ne dépend ni des autres couches, ni de EF Core, ni de MediatR.</summary>
    /// <param name="service">Service vérifié.</param>
    /// <param name="restrictToLayerNamespace">
    /// Faux (défaut) : tous les types de l'assembly sont vérifiés. Vrai : seuls ceux de l'espace de noms de la couche,
    /// pour isoler les types fautifs des tests des règles.
    /// </param>
    public static ArchitectureRuleResult DomainIsIndependent(ServiceAssemblies service, bool restrictToLayerNamespace = false) =>
        Check("5.A.1", service.Domain, service.DomainNamespace, DomainForbiddenNamespaces(service), restrictToLayerNamespace);

    /// <summary>5.A.2 : Application ne dépend ni d'Infrastructure, ni d'Api, ni de EF Core.</summary>
    /// <param name="service">Service vérifié.</param>
    /// <param name="restrictToLayerNamespace">Voir <see cref="DomainIsIndependent"/>.</param>
    public static ArchitectureRuleResult ApplicationDoesNotDependOnInfrastructure(ServiceAssemblies service, bool restrictToLayerNamespace = false) =>
        Check("5.A.2", service.Application, service.ApplicationNamespace, ApplicationForbiddenNamespaces(service), restrictToLayerNamespace);

    /// <summary>
    /// 5.A.3 : aucune couche du service ne dépend d'un autre service.
    /// </summary>
    /// <param name="service">Service vérifié.</param>
    /// <param name="otherServicePrefixes">Préfixes interdits ; par défaut, les 6 autres services de la plateforme.</param>
    /// <param name="restrictToLayerNamespace">Voir <see cref="DomainIsIndependent"/>.</param>
    public static ArchitectureRuleResult NoDependencyOnOtherServices(
        ServiceAssemblies service, IReadOnlyList<string>? otherServicePrefixes = null, bool restrictToLayerNamespace = false)
    {
        var forbidden = otherServicePrefixes ?? service.OtherServicePrefixes;
        var failures = new List<string>();
        foreach (var (assembly, ns) in new[]
                 {
                     (service.Domain, service.DomainNamespace),
                     (service.Application, service.ApplicationNamespace),
                     (service.Infrastructure, service.InfrastructureNamespace),
                     (service.Api, service.ApiNamespace),
                 })
        {
            failures.AddRange(Check("5.A.3", assembly, ns, forbidden, restrictToLayerNamespace).Failures);
        }

        return ArchitectureRuleResult.Of("5.A.3", failures);
    }

    /// <summary>Shared : <c>Healthy.Shared.Domain</c> ne dépend ni d'Application, Infrastructure, Web, EF Core ou MediatR.</summary>
    public static ArchitectureRuleResult SharedDomainIsIndependent(Assembly sharedDomain) =>
        Check("Shared.Domain", sharedDomain, "Healthy.Shared.Domain", SharedDomainForbiddenNamespaces, restrictToLayerNamespace: true);

    /// <summary>Shared : <c>Healthy.Shared.Application</c> ne dépend ni d'Infrastructure, Web ou EF Core.</summary>
    public static ArchitectureRuleResult SharedApplicationIsIndependent(Assembly sharedApplication) =>
        Check("Shared.Application", sharedApplication, SharedApplication, SharedApplicationForbiddenNamespaces, restrictToLayerNamespace: true);

    /// <summary>
    /// Applique la règle « les types ne dépendent d'aucun espace de noms interdit », à l'assembly entière ou aux seuls
    /// types de <paramref name="ns"/>. Échoue si l'ensemble vérifié est vide (non-vacuité). Le choix du mode est
    /// obligatoire (pas de défaut) pour qu'il ne puisse pas diverger silencieusement de celui des règles de service.
    /// </summary>
    public static ArchitectureRuleResult Check(
        string ruleName, Assembly assembly, string ns, IReadOnlyList<string> forbiddenNamespaces, bool restrictToLayerNamespace)
    {
        var all = Types.InAssembly(assembly);
        var scoped = all.That().ResideInNamespaceStartingWith(ns);
        var checkedTypes = restrictToLayerNamespace ? scoped.GetTypes() : all.GetTypes();
        if (!checkedTypes.Any())
        {
            return ArchitectureRuleResult.Of(ruleName,
                [$"No type found in {(restrictToLayerNamespace ? $"namespace '{ns}' of " : "")}{assembly.GetName().Name}: the rule would verify nothing."]);
        }

        var forbidden = forbiddenNamespaces.ToArray();
        var result = restrictToLayerNamespace
            ? scoped.ShouldNot().HaveDependencyOnAny(forbidden).GetResult()
            : all.ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        return ArchitectureRuleResult.Of(ruleName,
            (result.FailingTypeNames ?? []).Select(t => $"{t} depends on a forbidden namespace ({string.Join(", ", forbiddenNamespaces)})"));
    }
}
