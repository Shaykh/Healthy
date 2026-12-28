using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Healthy.Shared.Testing.Contracts;

/// <summary>
/// Hôte réel d'une API de service pour le test de couverture du contrat (D9, REV-09-002) : l'application est construite par son
/// <c>Program</c> (<c>WebApplicationFactory&lt;Program&gt;</c>), donc une route ajoutée dans <c>Program.cs</c> (API minimale,
/// <c>MapGroup</c>, extension propre au service) est vue par la vérification, comme à la Gateway.
/// </summary>
/// <remarks>
/// Aucun service d'arrière-plan n'est démarré (processeur d'outbox, consommateurs RabbitMQ, purge) : ni base ni courtier réels, donc aucun Docker.
/// Les chaînes de connexion sont factices, le contexte de données n'étant jamais ouvert.
/// </remarks>
/// <typeparam name="TProgram">Classe <c>Program</c> du service (<c>public partial class Program</c>).</typeparam>
/// <param name="withProbeRoute">Ajoute une route factice hors contrat (<c>GET /api/v1/__contract-probe</c>) pour prouver que le test la voit.</param>
public sealed class ContractCoverageHost<TProgram>(bool withProbeRoute = false) : WebApplicationFactory<TProgram>
    where TProgram : class
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=test;Username=test;Password=test");
        builder.UseSetting("ConnectionStrings:RabbitMQ", "amqp://guest:guest@localhost:5672/");
        builder.UseSetting("RabbitMQ:ExchangeName", "unit-test-exchange");
        builder.UseSetting("RateLimiting:Disabled", "true");
        builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);

        builder.ConfigureTestServices(services =>
        {
            // Aucun service d'arrière-plan : ils exigeraient PostgreSQL ou RabbitMQ.
            foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService)).ToList())
                services.Remove(descriptor);

            if (withProbeRoute)
                services.AddTransient<IStartupFilter, ProbeRouteStartupFilter>();
        });
    }

    /// <summary>
    /// Compare les routes réellement exposées par l'hôte au contrat (<c>x-service</c> = <paramref name="service"/>) et à la liste figée
    /// <c>Contract/legacy-endpoints.txt</c> copiée dans le dossier de sortie du projet de tests. Vérifie aussi que la politique de chaque route du contrat est égale à son <c>x-policy</c> (D10).
    /// </summary>
    /// <param name="service">Valeur de <c>x-service</c> du service dans <c>openapi.yaml</c>.</param>
    /// <param name="legacyCeiling">Plafond de la liste figée du service (voir <see cref="OpenApiContractCoverage.Verify"/>).</param>
    /// <param name="legacyPoliciesCeiling">Plafond de <c>Contract/legacy-policies.txt</c> (routes au contrat servies par l'implémentation héritée, exemptées de l'égalité de politique) ; 0 sans fichier. Ne se relève jamais.</param>
    /// <param name="exclude">Route qui n'est pas une opération de l'API (hors contrat) : désignée exactement par le test du service, avec sa justification.</param>
    public ContractCoverageResult Verify(string service, int legacyCeiling, int legacyPoliciesCeiling = 0, Func<RouteEndpoint, bool>? exclude = null)
    {
        var exposed = OpenApiContractCoverage.ExposedRoutes([Services.GetRequiredService<EndpointDataSource>()], exclude);
        var contract = OpenApiContractCoverage.ContractRoutes(OpenApiContractCoverage.FindOpenApiPath(), service);
        var legacy = OpenApiContractCoverage.ReadLegacyEndpoints(Path.Combine(AppContext.BaseDirectory, "Contract", "legacy-endpoints.txt"));
        var result = OpenApiContractCoverage.Verify(exposed, contract, legacy, legacyCeiling);
        var legacyPoliciesPath = Path.Combine(AppContext.BaseDirectory, "Contract", "legacy-policies.txt");
        var legacyPolicies = File.Exists(legacyPoliciesPath) ? OpenApiContractCoverage.ReadLegacyEndpoints(legacyPoliciesPath) : [];
        var policyFailures = OpenApiContractCoverage.VerifyPolicies([Services.GetRequiredService<EndpointDataSource>()], OpenApiContractCoverage.FindOpenApiPath(), service, legacy, legacyPolicies, legacyPoliciesCeiling, exclude);
        return result.WithFailures(policyFailures);
    }

    /// <summary>Ajoute une route factice, hors contrat et hors liste figée, à l'hôte réel.</summary>
    private sealed class ProbeRouteStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseEndpoints(endpoints => endpoints.MapGet("/api/v1/__contract-probe", () => "probe"));
        };
    }
}
