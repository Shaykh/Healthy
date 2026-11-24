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

    /// <summary>5.A.1 : Domain ne dépend ni des autres couches, ni de EF Core, ni de MediatR.</summary>
    public static ArchitectureRuleResult DomainIsIndependent(ServiceAssemblies service) =>
        Check("5.A.1", service.Domain, service.DomainNamespace,
        [
            service.ApplicationNamespace, service.InfrastructureNamespace, service.ApiNamespace,
            SharedApplication, SharedInfrastructure, SharedWeb, EntityFramework, MediatR,
        ]);

    /// <summary>5.A.2 : Application ne dépend ni d'Infrastructure, ni d'Api, ni de EF Core.</summary>
    public static ArchitectureRuleResult ApplicationDoesNotDependOnInfrastructure(ServiceAssemblies service) =>
        Check("5.A.2", service.Application, service.ApplicationNamespace,
        [
            service.InfrastructureNamespace, service.ApiNamespace,
            SharedInfrastructure, SharedWeb, EntityFramework,
        ]);

    /// <summary>
    /// 5.A.3 : aucune couche du service ne dépend d'un autre service.
    /// </summary>
    /// <param name="service">Service vérifié.</param>
    /// <param name="otherServicePrefixes">Préfixes interdits ; par défaut, les 6 autres services de la plateforme.</param>
    public static ArchitectureRuleResult NoDependencyOnOtherServices(
        ServiceAssemblies service, IReadOnlyList<string>? otherServicePrefixes = null)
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
            failures.AddRange(Check("5.A.3", assembly, ns, forbidden).Failures);
        }

        return ArchitectureRuleResult.Of("5.A.3", failures);
    }

    /// <summary>Shared : <c>Healthy.Shared.Domain</c> ne dépend ni d'Application, Infrastructure, Web, EF Core ou MediatR.</summary>
    public static ArchitectureRuleResult SharedDomainIsIndependent(Assembly sharedDomain) =>
        Check("Shared.Domain", sharedDomain, "Healthy.Shared.Domain",
            [SharedApplication, SharedInfrastructure, SharedWeb, EntityFramework, MediatR]);

    /// <summary>Shared : <c>Healthy.Shared.Application</c> ne dépend ni d'Infrastructure, Web ou EF Core.</summary>
    public static ArchitectureRuleResult SharedApplicationIsIndependent(Assembly sharedApplication) =>
        Check("Shared.Application", sharedApplication, SharedApplication,
            [SharedInfrastructure, SharedWeb, EntityFramework]);

    /// <summary>Applique la règle « les types de <paramref name="ns"/> ne dépendent d'aucun espace de noms interdit ».</summary>
    internal static ArchitectureRuleResult Check(
        string ruleName, Assembly assembly, string ns, IReadOnlyList<string> forbiddenNamespaces)
    {
        var types = Types.InAssembly(assembly).That().ResideInNamespaceStartingWith(ns);
        if (!types.GetTypes().Any())
        {
            return ArchitectureRuleResult.Of(ruleName,
                [$"No type found in namespace '{ns}' of {assembly.GetName().Name}: the rule would verify nothing."]);
        }

        var result = types.ShouldNot().HaveDependencyOnAny(forbiddenNamespaces.ToArray()).GetResult();
        return ArchitectureRuleResult.Of(ruleName,
            (result.FailingTypeNames ?? []).Select(t => $"{t} depends on a forbidden namespace ({string.Join(", ", forbiddenNamespaces)})"));
    }
}
