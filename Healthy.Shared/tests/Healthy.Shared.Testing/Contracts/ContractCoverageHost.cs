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
        builder.UseSetting("Authentication:Authority", string.Empty);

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
    /// <c>Contract/legacy-endpoints.txt</c> copiée dans le dossier de sortie du projet de tests.
    /// </summary>
    /// <param name="service">Valeur de <c>x-service</c> du service dans <c>openapi.yaml</c>.</param>
    /// <param name="legacyCeiling">Plafond de la liste figée du service (voir <see cref="OpenApiContractCoverage.Verify"/>).</param>
    public ContractCoverageResult Verify(string service, int legacyCeiling)
    {
        var exposed = OpenApiContractCoverage.ExposedRoutes([Services.GetRequiredService<EndpointDataSource>()]);
        var contract = OpenApiContractCoverage.ContractRoutes(OpenApiContractCoverage.FindOpenApiPath(), service);
        var legacy = OpenApiContractCoverage.ReadLegacyEndpoints(Path.Combine(AppContext.BaseDirectory, "Contract", "legacy-endpoints.txt"));
        return OpenApiContractCoverage.Verify(exposed, contract, legacy, legacyCeiling);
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
