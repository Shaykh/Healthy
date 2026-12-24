using Healthy.Shared.Testing.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using YamlDotNet.RepresentationModel;
using Yarp.ReverseProxy.Configuration;

namespace Healthy.Gateway.Tests;

/// <summary>
/// Itération 13 (corrections du point d'arrêt 3) : la Gateway applique une politique de repli « utilisateur authentifié » à toutes ses routes proxy ;
/// une opération anonyme du contrat (<c>x-policy: POL-100</c> ou <c>security: []</c>) doit donc être servie par une route portant
/// <c>AuthorizationPolicy: anonymous</c>, sinon la Gateway la refuse en <c>401</c> (anomalie des routes publiques de Directory, itération 12).
/// Le test est dérivé de <c>openapi.yaml</c> ; inversement, aucune opération protégée ne doit atteindre une route anonyme.
/// </summary>
public class AnonymousRoutesContractTests
{
    /// <summary>
    /// Opérations anonymes du contrat dont le service n'existe pas encore (aucune route de la Gateway à ce jour) : à retirer de cette liste, avec l'ajout
    /// de leur route anonyme, lors de leur livraison. Toute autre opération anonyme sans route fait échouer le test.
    /// </summary>
    private static readonly HashSet<string> NotYetRouted = new(StringComparer.OrdinalIgnoreCase)
    {
        "POST /api/v1/payments/webhooks/{provider}",
        // Itération 16 (Task 3) : contrat posé avant le code ; la route anonyme `booking-conditions-v1` est ajoutée à la Gateway par la Task 5 (D17), qui retire cette ligne.
        "GET /api/v1/booking-conditions"
    };

    private sealed record Operation(string Method, string Path, bool Anonymous);

    private static IReadOnlyList<RouteConfig> LoadRoutes()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
        });
        return factory.Services.GetRequiredService<IProxyConfigProvider>().GetConfig().Routes;
    }

    private static List<Operation> LoadOperations()
    {
        var yaml = new YamlStream();
        using (var reader = new StreamReader(OpenApiContractCoverage.FindOpenApiPath()))
            yaml.Load(reader);

        var paths = (YamlMappingNode)((YamlMappingNode)yaml.Documents[0].RootNode).Children[new YamlScalarNode("paths")];
        var operations = new List<Operation>();
        foreach (var (pathKey, pathNode) in paths.Children)
        {
            foreach (var (methodKey, node) in ((YamlMappingNode)pathNode).Children)
            {
                var method = ((YamlScalarNode)methodKey).Value!;
                if (node is not YamlMappingNode operation || !new[] { "get", "post", "put", "patch", "delete" }.Contains(method))
                    continue;

                var policy = operation.Children.TryGetValue(new YamlScalarNode("x-policy"), out var p) ? ((YamlScalarNode)p).Value : null;
                var noSecurity = operation.Children.TryGetValue(new YamlScalarNode("security"), out var s) && s is YamlSequenceNode { Children.Count: 0 };
                operations.Add(new Operation(method.ToUpperInvariant(), ((YamlScalarNode)pathKey).Value!, policy == "POL-100" || noSecurity));
            }
        }

        return operations;
    }

    /// <summary>Route du proxy qui sert le chemin : un gabarit sans <c>catch-all</c> égal au chemin l'emporte, sinon le préfixe <c>catch-all</c> le plus long.</summary>
    private static RouteConfig? Resolve(IReadOnlyList<RouteConfig> routes, string contractPath)
    {
        var segments = contractPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        RouteConfig? best = null;
        var bestScore = -1;
        foreach (var route in routes)
        {
            var template = route.Match.Path!.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var catchAll = template.Length > 0 && template[^1].StartsWith("{**", StringComparison.Ordinal);
            var fixedCount = catchAll ? template.Length - 1 : template.Length;
            if (catchAll ? segments.Length < fixedCount : segments.Length != fixedCount)
                continue;

            var matches = true;
            for (var i = 0; i < fixedCount && matches; i++)
            {
                var isParameter = template[i].StartsWith('{') && segments[i].StartsWith('{');
                matches = isParameter || (!template[i].StartsWith('{') && string.Equals(template[i], segments[i], StringComparison.OrdinalIgnoreCase));
            }

            if (!matches)
                continue;

            // Sans catch-all : correspondance exacte, la plus spécifique ; avec catch-all : plus il y a de segments fixes, mieux c'est.
            var score = (catchAll ? 0 : 1000) + fixedCount;
            if (score > bestScore)
            {
                best = route;
                bestScore = score;
            }
        }

        return best;
    }

    [Fact]
    public void Given_AnonymousOperationsOfTheContract_When_ReadingProxyConfiguration_Then_EachRouteIsAnonymous()
    {
        var routes = LoadRoutes();
        var anonymous = LoadOperations().Where(operation => operation.Anonymous).ToList();
        anonymous.ShouldNotBeEmpty();

        var failures = new List<string>();
        foreach (var operation in anonymous)
        {
            var key = $"{operation.Method} {operation.Path}";
            var route = Resolve(routes, operation.Path);
            if (route is null)
            {
                if (!NotYetRouted.Contains(key))
                    failures.Add($"{key}: no Gateway route serves this anonymous operation");
            }
            else if (!string.Equals(route.AuthorizationPolicy, "anonymous", StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"{key}: route '{route.RouteId}' is not anonymous (policy '{route.AuthorizationPolicy ?? "default"}'), the Gateway would answer 401");
            }
        }

        failures.ShouldBeEmpty(string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Given_ProtectedOperationsOfTheContract_When_ReadingProxyConfiguration_Then_NoAnonymousRouteServesThem()
    {
        var routes = LoadRoutes();
        var failures = new List<string>();
        foreach (var operation in LoadOperations().Where(operation => !operation.Anonymous))
        {
            var route = Resolve(routes, operation.Path);
            if (route is not null && string.Equals(route.AuthorizationPolicy, "anonymous", StringComparison.OrdinalIgnoreCase))
                failures.Add($"{operation.Method} {operation.Path}: served by the anonymous route '{route.RouteId}'");
        }

        failures.ShouldBeEmpty(string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Given_AnonymousRoutesOfTheGateway_When_ReadingProxyConfiguration_Then_EachOneIsBackedByAnAnonymousOperation()
    {
        var operations = LoadOperations().Where(operation => operation.Anonymous).ToList();

        foreach (var route in LoadRoutes().Where(route => string.Equals(route.AuthorizationPolicy, "anonymous", StringComparison.OrdinalIgnoreCase)))
            operations.Any(operation => Resolve(new[] { route }, operation.Path) is not null).ShouldBeTrue($"route '{route.RouteId}' is anonymous without an anonymous operation of the contract");
    }
}
