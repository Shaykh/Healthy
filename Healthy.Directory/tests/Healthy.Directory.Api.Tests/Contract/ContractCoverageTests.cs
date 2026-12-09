using Healthy.Shared.Testing.Contracts;
using Shouldly;
using Xunit;
using Xunit.Sdk;

namespace Healthy.Directory.Api.Tests.Contract;

/// <summary>
/// D9 (CT-09-010) : toute route exposée par l'API Directory figure dans <c>docs/api-reference/openapi.yaml</c> (<c>x-service: Directory</c>) ou dans
/// <c>legacy-endpoints.txt</c> (ici les seuls health checks) ; chaque route porte la politique de son <c>x-policy</c>. Les routes du contrat servies à une itération
/// ultérieure (recherche publique, profils publics, paramètres de plateforme) ne sont pas exposées : le test vérifie les routes exposées, pas l'inverse.
/// </summary>
public class ContractCoverageTests
{
    private const string Service = "Directory";

    /// <summary>Plafond de la liste figée : ne jamais le relever ; le baisser à chaque ligne retirée.</summary>
    private const int LegacyEndpointCeiling = 3;

    /// <summary>Plafond de <c>legacy-policies.txt</c> : aucune route de Directory n'est servie par une implémentation héritée.</summary>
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
