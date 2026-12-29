using Healthy.Shared.Testing.Contracts;
using Microsoft.AspNetCore.Routing;
using Shouldly;
using Xunit;
using Xunit.Sdk;

namespace Healthy.Payment.Api.Tests.Contract;

/// <summary>Toute route exposée par l'API Payment figure dans <c>openapi.yaml</c> (<c>x-service: Payment</c>) avec la politique de son <c>x-policy</c>.</summary>
public class ContractCoverageTests
{
    private const string Service = "Payment";

    /// <summary>Seules les trois routes de santé : ne jamais relever.</summary>
    private const int LegacyEndpointCeiling = 3;

    private const int LegacyPoliciesCeiling = 0;

    [Fact]
    public void Given_ExposedRoutes_When_ComparedToContractAndLegacyList_Then_EveryRouteIsCoveredAndTheListStaysCurrent()
    {
        using var host = new ContractCoverageHost<Program>();

        host.Verify(Service, LegacyEndpointCeiling, LegacyPoliciesCeiling, IsSimulatorPage).ThrowIfFailed();
    }

    /// <summary>
    /// Seule exception : la page de paiement du simulateur (gabarit exact, <c>GET</c> seul), une page HTML statique servie hors Production, qui n'est pas une opération de l'API.
    /// </summary>
    private static bool IsSimulatorPage(RouteEndpoint endpoint) =>
        endpoint.RoutePattern.RawText == SimulatorCheckoutPage.Route && endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods is ["GET"];

    [Fact]
    public void Given_RouteAddedToTheRealHostOutsideContractAndLegacyList_When_Verified_Then_CoverageFails()
    {
        using var host = new ContractCoverageHost<Program>(withProbeRoute: true);

        var result = host.Verify(Service, LegacyEndpointCeiling, LegacyPoliciesCeiling, IsSimulatorPage);

        result.Failures.ShouldContain(failure => failure.Contains("GET /api/__contract-probe"));
        Should.Throw<XunitException>(result.ThrowIfFailed);
    }
}
