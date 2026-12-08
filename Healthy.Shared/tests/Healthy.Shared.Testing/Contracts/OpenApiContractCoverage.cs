using System.Text.RegularExpressions;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Xunit.Sdk;
using YamlDotNet.RepresentationModel;

namespace Healthy.Shared.Testing.Contracts;

/// <summary>
/// Couverture du contrat REST (D9, règle « contrat d'abord ») : toute route exposée par un service doit figurer dans
/// <c>docs/api-reference/openapi.yaml</c> (opérations dont <c>x-service</c> désigne le service) <b>ou</b> dans la liste figée
/// <c>legacy-endpoints.txt</c> du service. Cette liste ne peut que décroître : une ligne qui n'est plus exposée fait échouer la vérification,
/// et les lignes doivent rester triées (ordre ordinal) et sans doublon.
/// </summary>
/// <remarks>
/// Une route est comparée sous la forme <c>MÉTHODE gabarit</c> normalisée : gabarit en minuscules, commençant par <c>/</c>, chaque paramètre
/// <c>{nom}</c> ou <c>{nom:contrainte}</c> remplacé par <c>{}</c>, segment de version (<c>/api/v1/</c> du contrat, <c>/api/v{version:apiVersion}/</c> des contrôleurs)
/// supprimé pour que les préfixes <c>/api/</c>, <c>/api/v{version}/</c> et <c>/api/v1/</c> désignent la même route ; une version littérale autre
/// (<c>/api/v2/…</c>) est conservée et doit figurer telle quelle au contrat. Une route sans méthode (health checks) porte la méthode <c>ANY</c>.
/// La vérification des politiques (<c>x-policy</c>, D10, itération 11) est portée par <see cref="VerifyPolicies(IEnumerable{EndpointDataSource}, string, string, IReadOnlyList{string}, Func{RouteEndpoint, bool}?)"/>.
/// </remarks>
public static partial class OpenApiContractCoverage
{
    private static readonly string[] HttpMethods = ["get", "put", "post", "delete", "options", "head", "patch", "trace"];

    /// <summary>Méthode portée par les routes sans restriction de méthode (health checks).</summary>
    public const string AnyMethod = "ANY";

    /// <summary>Remonte les dossiers parents depuis <paramref name="startDirectory"/> jusqu'à trouver <c>docs/api-reference/openapi.yaml</c>.</summary>
    /// <param name="startDirectory">Dossier de départ ; à défaut, le dossier de l'exécutable de test.</param>
    /// <exception cref="FileNotFoundException">Le fichier n'est trouvé dans aucun dossier parent.</exception>
    public static string FindOpenApiPath(string? startDirectory = null)
    {
        var directory = new DirectoryInfo(startDirectory ?? AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "docs", "api-reference", "openapi.yaml");
            if (File.Exists(candidate))
                return candidate;
            directory = directory.Parent;
        }

        throw new FileNotFoundException("docs/api-reference/openapi.yaml was not found in any parent directory.");
    }

    /// <summary>Normalise une route : <c>MÉTHODE gabarit</c> (voir les remarques de la classe).</summary>
    public static string Normalize(string method, string template)
    {
        var path = "/" + template.Trim().TrimStart('/');
        path = ParameterRegex().Replace(path, "{}");
        path = VersionSegmentRegex().Replace(path, "/api/");
        if (path.Length > 1)
            path = path.TrimEnd('/');
        return $"{method.ToUpperInvariant()} {path.ToLowerInvariant()}";
    }

    /// <summary>Opérations du contrat dont <c>x-service</c> vaut <paramref name="service"/>, normalisées (<c>MÉTHODE gabarit</c>).</summary>
    public static IReadOnlySet<string> ContractRoutes(string openApiPath, string service)
    {
        var yaml = new YamlStream();
        using (var reader = new StreamReader(openApiPath))
            yaml.Load(reader);

        var routes = new HashSet<string>(StringComparer.Ordinal);
        if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is not YamlMappingNode root
            || !root.Children.TryGetValue(new YamlScalarNode("paths"), out var pathsNode) || pathsNode is not YamlMappingNode paths)
            return routes;

        foreach (var (pathKey, pathNode) in paths.Children)
        {
            if (pathNode is not YamlMappingNode operations)
                continue;

            foreach (var (methodKey, operationNode) in operations.Children)
            {
                var method = ((YamlScalarNode)methodKey).Value ?? string.Empty;
                if (!HttpMethods.Contains(method, StringComparer.OrdinalIgnoreCase) || operationNode is not YamlMappingNode operation)
                    continue;

                if (operation.Children.TryGetValue(new YamlScalarNode("x-service"), out var owner)
                    && string.Equals(((YamlScalarNode)owner).Value, service, StringComparison.Ordinal))
                    routes.Add(Normalize(method, ((YamlScalarNode)pathKey).Value ?? string.Empty));
            }
        }

        return routes;
    }

    /// <summary>
    /// Routes exposées par l'application : tous les points de terminaison de type route (contrôleurs, health checks...), un par méthode HTTP,
    /// normalisés. L'application doit avoir été construite comme dans <c>Program</c> (pipeline mappé), sans être démarrée.
    /// </summary>
    public static IReadOnlySet<string> ExposedRoutes(IEndpointRouteBuilder app) => ExposedRoutes(app.DataSources);

    /// <summary>
    /// Idem pour des sources de points de terminaison (par exemple celles d'un hôte démarré par <c>WebApplicationFactory</c>).
    /// </summary>
    /// <param name="sources">Sources de points de terminaison.</param>
    /// <param name="exclude">Routes à ignorer, par exemple celles que le proxy de la Gateway crée à partir de sa configuration.</param>
    public static IReadOnlySet<string> ExposedRoutes(IEnumerable<EndpointDataSource> sources, Func<RouteEndpoint, bool>? exclude = null)
    {
        var routes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var endpoint in sources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Where(e => !(exclude?.Invoke(e) ?? false)))
        {
            var template = endpoint.RoutePattern.RawText ?? string.Empty;
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            if (methods is null || methods.Count == 0)
                routes.Add(Normalize(AnyMethod, template));
            else
                foreach (var method in methods)
                    routes.Add(Normalize(method, template));
        }

        return routes;
    }

    /// <summary>
    /// Politiques (<c>x-policy</c>) des opérations du contrat dont <c>x-service</c> vaut <paramref name="service"/>, par route normalisée (<c>MÉTHODE gabarit</c>) ;
    /// la valeur est <see langword="null"/> si l'opération n'a pas de <c>x-policy</c>.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> ContractPolicies(string openApiPath, string service)
    {
        var policies = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var operation in ContractOperations(openApiPath).Where(o => string.Equals(o.Service, service, StringComparison.Ordinal)))
            policies[Normalize(operation.Method, operation.Path)] = operation.Policy;
        return policies;
    }

    /// <summary>Identifiants <c>x-policy</c> distincts du contrat (tous services).</summary>
    public static IReadOnlySet<string> ContractPolicyIds(string openApiPath) =>
        ContractOperations(openApiPath).Select(o => o.Policy).OfType<string>().ToHashSet(StringComparer.Ordinal);

    /// <summary>Opérations du contrat (tous services) dépourvues de <c>x-policy</c>, sous la forme <c>MÉTHODE chemin</c>.</summary>
    public static IReadOnlyList<string> OperationsWithoutPolicy(string openApiPath) =>
        ContractOperations(openApiPath).Where(o => string.IsNullOrWhiteSpace(o.Policy)).Select(o => $"{o.Method.ToUpperInvariant()} {o.Path}").ToList();

    /// <summary>
    /// Vérifie que la politique de chaque route exposée du service est égale à son <c>x-policy</c> (D10, sécurité § 10). Une route absente du contrat, ou de la liste figée
    /// <paramref name="legacy"/>, n'est pas examinée ici (la couverture du contrat s'en charge). Règles :
    /// la politique de l'action (<c>[Authorize(Policy = …)]</c>, contrôleur et action confondus) est exactement <c>x-policy</c> ;
    /// pour POL-100 et POL-101 (anonymes) la route porte <c>[AllowAnonymous]</c> et sa politique éventuelle est <c>x-policy</c> (l'attribut <c>[Authorize(Policy = …)]</c> y est facultatif : l'analyseur ASP0026 signale un <c>[Authorize]</c> neutralisé par <c>[AllowAnonymous]</c>) ; pour toute autre politique, <c>[AllowAnonymous]</c> est refusé
    /// (il contournerait la politique).
    /// </summary>
    /// <param name="app">Application construite comme dans <c>Program</c> (pipeline mappé), sans être démarrée.</param>
    /// <param name="openApiPath">Chemin de <c>openapi.yaml</c>.</param>
    /// <param name="service">Valeur de <c>x-service</c> du service.</param>
    /// <param name="legacy">Lignes de la liste figée du service (routes exclues).</param>
    /// <param name="legacyPolicies">Lignes de <c>Contract/legacy-policies.txt</c> : routes présentes au contrat mais servies par l'implémentation héritée (politique héritée), exemptées de l'égalité de politique jusqu'à leur migration ; une entrée qui ne correspond plus à une route exposée et présente au contrat, une liste non triée ou en doublon, ou au-dessus de <paramref name="legacyPoliciesCeiling"/>, fait échouer la vérification.</param>
    /// <param name="legacyPoliciesCeiling">Plafond de la liste <paramref name="legacyPolicies"/>, écrit en constante dans le test du service ; ne se relève jamais, se baisse à chaque route migrée.</param>
    /// <param name="exclude">Routes à ignorer, par exemple celles que le proxy de la Gateway crée à partir de sa configuration.</param>
    /// <returns>Les écarts constatés ; vide quand toutes les politiques sont conformes.</returns>
    public static IReadOnlyList<string> VerifyPolicies(IEndpointRouteBuilder app, string openApiPath, string service, IReadOnlyList<string> legacy, IReadOnlyList<string>? legacyPolicies = null, int legacyPoliciesCeiling = 0, Func<RouteEndpoint, bool>? exclude = null) =>
        VerifyPolicies(app.DataSources, openApiPath, service, legacy, legacyPolicies, legacyPoliciesCeiling, exclude);

    /// <inheritdoc cref="VerifyPolicies(IEndpointRouteBuilder, string, string, IReadOnlyList{string}, IReadOnlyList{string}, int, Func{RouteEndpoint, bool}?)"/>
    /// <param name="sources">Sources de points de terminaison (par exemple celles d'un hôte démarré par <c>WebApplicationFactory</c>).</param>
    /// <param name="openApiPath">Chemin de <c>openapi.yaml</c>.</param>
    /// <param name="service">Valeur de <c>x-service</c> du service.</param>
    /// <param name="legacy">Lignes de la liste figée du service (routes exclues).</param>
    /// <param name="legacyPolicies">Lignes de <c>Contract/legacy-policies.txt</c> (voir la surcharge sur <see cref="IEndpointRouteBuilder"/>).</param>
    /// <param name="legacyPoliciesCeiling">Plafond de <paramref name="legacyPolicies"/>.</param>
    /// <param name="exclude">Routes à ignorer.</param>
    public static IReadOnlyList<string> VerifyPolicies(IEnumerable<EndpointDataSource> sources, string openApiPath, string service, IReadOnlyList<string> legacy, IReadOnlyList<string>? legacyPolicies = null, int legacyPoliciesCeiling = 0, Func<RouteEndpoint, bool>? exclude = null)
    {
        legacyPolicies ??= [];
        var legacyPoliciesSet = legacyPolicies.ToHashSet(StringComparer.Ordinal);
        var exposedContractRoutes = new HashSet<string>(StringComparer.Ordinal);
        var contract = ContractPolicies(openApiPath, service);
        var legacySet = legacy.ToHashSet(StringComparer.Ordinal);
        var failures = new List<string>();

        foreach (var endpoint in sources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Where(e => !(exclude?.Invoke(e) ?? false)))
        {
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            if (methods is null || methods.Count == 0)
                continue;

            var declared = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(data => data.Policy)
                .Where(policy => !string.IsNullOrWhiteSpace(policy))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(policy => policy, StringComparer.Ordinal)
                .ToList();
            var allowsAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

            foreach (var method in methods)
            {
                var route = Normalize(method, endpoint.RoutePattern.RawText ?? string.Empty);
                if (legacySet.Contains(route) || !contract.TryGetValue(route, out var expected) || string.IsNullOrWhiteSpace(expected))
                    continue;
                exposedContractRoutes.Add(route);
                if (legacyPoliciesSet.Contains(route))
                    continue;

                var anonymousPolicy = expected is Policies.Public or Policies.ProviderWebhook;
                var actual = declared.Count == 0 ? "none" : string.Join(", ", declared);
                if (anonymousPolicy ? declared.Count > 1 || (declared.Count == 1 && declared[0] != expected) : declared.Count != 1 || declared[0] != expected)
                {
                    failures.Add($"Route '{route}' has policy '{actual}' but docs/api-reference/openapi.yaml declares x-policy '{expected}': the policy of the action must equal its x-policy.");
                    continue;
                }

                if (anonymousPolicy && !allowsAnonymous)
                    failures.Add($"Route '{route}' has x-policy '{expected}' (anonymous) but the action lacks [AllowAnonymous].");
                else if (!anonymousPolicy && allowsAnonymous)
                    failures.Add($"Route '{route}' has x-policy '{expected}' but carries [AllowAnonymous], which bypasses the policy.");
            }
        }

        if (legacyPolicies.Count > legacyPoliciesCeiling)
            failures.Add($"legacy-policies.txt has {legacyPolicies.Count} lines, above its ceiling of {legacyPoliciesCeiling}: the list can only shrink, migrate the route to its x-policy instead (never raise the ceiling).");
        foreach (var entry in legacyPolicies.Where(entry => !exposedContractRoutes.Contains(entry)))
            failures.Add($"legacy-policies.txt lists '{entry}' which is no longer an exposed route of the contract: remove the line (the list can only shrink).");
        if (legacyPoliciesSet.Count != legacyPolicies.Count)
            failures.Add("legacy-policies.txt contains duplicate lines.");
        if (!legacyPolicies.SequenceEqual(legacyPolicies.Order(StringComparer.Ordinal)))
            failures.Add("legacy-policies.txt is not sorted (ordinal order).");

        return failures;
    }

    private sealed record ContractOperation(string Service, string Method, string Path, string? Policy);

    private static List<ContractOperation> ContractOperations(string openApiPath)
    {
        var yaml = new YamlStream();
        using (var reader = new StreamReader(openApiPath))
            yaml.Load(reader);

        var operations = new List<ContractOperation>();
        if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is not YamlMappingNode root
            || !root.Children.TryGetValue(new YamlScalarNode("paths"), out var pathsNode) || pathsNode is not YamlMappingNode paths)
            return operations;

        foreach (var (pathKey, pathNode) in paths.Children)
        {
            if (pathNode is not YamlMappingNode methods)
                continue;

            foreach (var (methodKey, operationNode) in methods.Children)
            {
                var method = ((YamlScalarNode)methodKey).Value ?? string.Empty;
                if (!HttpMethods.Contains(method, StringComparer.OrdinalIgnoreCase) || operationNode is not YamlMappingNode operation)
                    continue;

                var service = operation.Children.TryGetValue(new YamlScalarNode("x-service"), out var owner) ? ((YamlScalarNode)owner).Value ?? string.Empty : string.Empty;
                var policy = operation.Children.TryGetValue(new YamlScalarNode("x-policy"), out var policyNode) ? ((YamlScalarNode)policyNode).Value : null;
                operations.Add(new ContractOperation(service, method, ((YamlScalarNode)pathKey).Value ?? string.Empty, policy));
            }
        }

        return operations;
    }

    /// <summary>Lit la liste figée : une route par ligne (<c>MÉTHODE gabarit</c>) ; lignes vides et commentaires (<c>#</c>) ignorés.</summary>
    public static IReadOnlyList<string> ReadLegacyEndpoints(string path) =>
        File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();

    /// <summary>Compare les routes exposées au contrat et à la liste figée.</summary>
    /// <param name="exposed">Routes exposées (<see cref="ExposedRoutes"/>).</param>
    /// <param name="contract">Routes du contrat du service (<see cref="ContractRoutes"/>).</param>
    /// <param name="legacy">Lignes de la liste figée (<see cref="ReadLegacyEndpoints"/>).</param>
    /// <param name="legacyCeiling">
    /// Plafond de lignes de la liste figée, écrit en constante dans le test du service (REV-09-003) : ajouter une ligne dépasse le plafond et fait échouer
    /// la vérification. Le plafond ne se relève jamais ; il se baisse quand une ligne est retirée (la route est passée au contrat).
    /// </param>
    public static ContractCoverageResult Verify(IReadOnlySet<string> exposed, IReadOnlySet<string> contract, IReadOnlyList<string> legacy, int legacyCeiling)
    {
        var failures = new List<string>();
        if (legacy.Count > legacyCeiling)
            failures.Add($"legacy-endpoints.txt has {legacy.Count} lines, above its ceiling of {legacyCeiling}: the list can only shrink, add the route to docs/api-reference/openapi.yaml instead (never raise the ceiling).");
        var legacySet = legacy.ToHashSet(StringComparer.Ordinal);

        foreach (var route in exposed.Order(StringComparer.Ordinal).Where(r => !contract.Contains(r) && !legacySet.Contains(r)))
            failures.Add($"Exposed route '{route}' is neither in docs/api-reference/openapi.yaml (x-service of this service) nor in legacy-endpoints.txt: add it to the contract first.");

        foreach (var line in legacy.Where(l => !exposed.Contains(l)))
            failures.Add($"legacy-endpoints.txt lists '{line}' which is no longer exposed: remove the line (the list can only shrink).");

        if (legacySet.Count != legacy.Count)
            failures.Add("legacy-endpoints.txt contains duplicate lines.");

        if (!legacy.SequenceEqual(legacy.Order(StringComparer.Ordinal)))
            failures.Add("legacy-endpoints.txt is not sorted (ordinal order).");

        return new ContractCoverageResult(exposed.Count, failures);
    }

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex ParameterRegex();

    // Seules les formes sans numéro (/api/…, /api/v{version}/…) et la version 1 littérale du contrat sont confondues ;
    // une version littérale autre (/api/v2/…) garde son numéro et doit figurer telle quelle au contrat (REV-09-004).
    [GeneratedRegex(@"^/api/v(1|\{\})/", RegexOptions.IgnoreCase)]
    private static partial Regex VersionSegmentRegex();
}

/// <summary>Résultat de <see cref="OpenApiContractCoverage.Verify"/>.</summary>
/// <param name="RoutesChecked">Nombre de routes exposées examinées.</param>
/// <param name="Failures">Écarts constatés ; vide quand la couverture est complète.</param>
public sealed record ContractCoverageResult(int RoutesChecked, IReadOnlyList<string> Failures)
{
    /// <summary>Renvoie un résultat qui ajoute <paramref name="failures"/> aux écarts de celui-ci (par exemple les écarts de politique).</summary>
    public ContractCoverageResult WithFailures(IEnumerable<string> failures) => this with { Failures = [.. Failures, .. failures] };

    /// <summary>Lève une exception de test listant les écarts, ou si aucune route n'a été examinée (vérification vide).</summary>
    public void ThrowIfFailed()
    {
        if (RoutesChecked == 0)
            throw new XunitException("No exposed route was found: the coverage check would be vacuous.");

        if (Failures.Count > 0)
            throw new XunitException($"Contract coverage failed ({Failures.Count}):{Environment.NewLine}{string.Join(Environment.NewLine, Failures)}");
    }
}
