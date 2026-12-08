using Healthy.Shared.Testing.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using Xunit.Sdk;
using Yarp.ReverseProxy.Model;

namespace Healthy.Gateway.Tests.Contract;

/// <summary>
/// D9 (CT-09-010) : la Gateway n'a pas de contrat propre dans <c>openapi.yaml</c> (aucune opération n'a <c>x-service: Gateway</c>) ; ses routes propres
/// (santé et documents OpenAPI des services) sont dans <c>legacy-endpoints.txt</c>. Les routes du proxy YARP, créées depuis la configuration
/// <c>ReverseProxy</c> et portées par les contrats des services, sont ignorées. Toute autre route fait échouer le test.
/// </summary>
public class ContractCoverageTests
{
    private const string Service = "Gateway";

    /// <summary>Plafond de la liste figée : ne jamais le relever (D9, REV-09-003) ; le baisser à chaque ligne retirée.</summary>
    private const int LegacyEndpointCeiling = 4;

    private static WebApplicationFactory<Program> CreateFactory(bool withProbeRoute = false) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            if (withProbeRoute)
                builder.ConfigureServices(services => services.AddTransient<IStartupFilter, ProbeRouteStartupFilter>());
        });

    private static ContractCoverageResult Verify(WebApplicationFactory<Program> factory)
    {
        var sources = factory.Services.GetRequiredService<EndpointDataSource>();
        var exposed = OpenApiContractCoverage.ExposedRoutes([sources], endpoint => endpoint.Metadata.GetMetadata<RouteModel>() is not null);
        var contract = OpenApiContractCoverage.ContractRoutes(OpenApiContractCoverage.FindOpenApiPath(), Service);
        var legacy = OpenApiContractCoverage.ReadLegacyEndpoints(Path.Combine(AppContext.BaseDirectory, "Contract", "legacy-endpoints.txt"));
        var policyFailures = OpenApiContractCoverage.VerifyPolicies([sources], OpenApiContractCoverage.FindOpenApiPath(), Service, legacy, exclude: endpoint => endpoint.Metadata.GetMetadata<RouteModel>() is not null);
        return OpenApiContractCoverage.Verify(exposed, contract, legacy, LegacyEndpointCeiling).WithFailures(policyFailures);
    }

    [Fact]
    public void Given_OwnRoutesOfTheGateway_When_ComparedToLegacyList_Then_EveryRouteIsCoveredAndTheListStaysCurrent()
    {
        using var factory = CreateFactory();

        Verify(factory).ThrowIfFailed();
    }

    [Fact]
    public void Given_RouteOutsideContractAndLegacyList_When_Verified_Then_CoverageFails()
    {
        using var factory = CreateFactory(withProbeRoute: true);

        var result = Verify(factory);

        result.Failures.ShouldContain(failure => failure.Contains("GET /api/__contract-probe"));
        Should.Throw<XunitException>(result.ThrowIfFailed);
    }

    /// <summary>Ajoute une route factice, hors contrat et hors liste figée, à l'hôte de test.</summary>
    private sealed class ProbeRouteStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseEndpoints(endpoints => endpoints.MapGet("/api/v1/__contract-probe", () => "probe"));
        };
    }
}
