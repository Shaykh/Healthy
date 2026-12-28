using Healthy.Shared.Testing.Contracts;
using Shouldly;
using Xunit;
using Xunit.Sdk;

namespace Healthy.Notification.Api.Tests.Contract;

/// <summary>
/// D9 (CT-09-010) : toute route exposée par l'API Notification figure dans <c>docs/api-reference/openapi.yaml</c> (<c>x-service: Notification</c>) ou dans
/// <c>legacy-endpoints.txt</c> (routes d'avant le contrat, liste qui ne peut que décroître). L'hôte est celui de <c>Program</c>
/// (<c>WebApplicationFactory&lt;Program&gt;</c>, sans service d'arrière-plan ni Docker) : une route ajoutée dans <c>Program.cs</c> est donc vue (REV-09-002).
/// </summary>
public class ContractCoverageTests
{
    private const string Service = "Notification";

    /// <summary>Plafond de la liste figée : ne jamais le relever (D9, REV-09-003) ; le baisser à chaque ligne retirée.</summary>
    private const int LegacyEndpointCeiling = 3;

    /// <summary>Plafond de <c>legacy-policies.txt</c> (routes au contrat servies par l'implémentation héritée, D10) : ne jamais le relever ; le baisser à chaque route migrée.</summary>
    private const int LegacyPoliciesCeiling = 0;

    [Fact]
    public void Given_ExposedRoutes_When_ComparedToContractAndLegacyList_Then_EveryRouteIsCoveredAndTheListStaysCurrent()
    {
        using var host = new ContractCoverageHost<Program>();

        host.Verify(Service, LegacyEndpointCeiling, LegacyPoliciesCeiling).ThrowIfFailed();
    }

    [Fact]
    public void Given_RouteAddedToTheRealHostOutsideContractAndLegacyList_When_Verified_Then_CoverageFails()
    {
        using var host = new ContractCoverageHost<Program>(withProbeRoute: true);

        var result = host.Verify(Service, LegacyEndpointCeiling, LegacyPoliciesCeiling);

        result.Failures.ShouldContain(failure => failure.Contains("GET /api/__contract-probe"));
        Should.Throw<XunitException>(result.ThrowIfFailed);
    }
}
