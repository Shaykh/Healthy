using Healthy.Shared.Testing.Contracts;
using Shouldly;
using Xunit.Sdk;

namespace Healthy.Shared.Web.Tests.Contracts;

/// <summary>D9 : normalisation des routes, lecture du contrat filtré par <c>x-service</c> et règles de comparaison de <see cref="OpenApiContractCoverage"/>.</summary>
public sealed class OpenApiContractCoverageTests
{
    private const string Yaml = """
        openapi: 3.1.0
        paths:
          /api/v1/patients/me/favorites:
            get:
              operationId: listMyFavorites
              x-service: Patient
            post:
              operationId: addFavorite
              x-service: Patient
          /api/v1/patients/me/favorites/{favoriteId}:
            delete:
              operationId: removeFavorite
              x-service: Patient
          /api/v1/directory/search:
            get:
              operationId: searchDirectory
              x-service: Directory
        """;

    [Theory]
    [InlineData("GET", "api/v{version:apiVersion}/Patients/{id:guid}", "GET /api/patients/{}")]
    [InlineData("get", "/api/Patients/{id}", "GET /api/patients/{}")]
    [InlineData("POST", "/api/v1/patients/me/favorites", "POST /api/patients/me/favorites")]
    [InlineData("ANY", "health/ready", "ANY /health/ready")]
    [InlineData("GET", "/swagger/docs/{clusterId}.json", "GET /swagger/docs/{}.json")]
    [InlineData("GET", "/api/patients/", "GET /api/patients")]
    [InlineData("GET", "/api/v2/Patients/{id}", "GET /api/v2/patients/{}")]
    [InlineData("GET", "api/v{version:apiVersion}/patients", "GET /api/patients")]
    public void Given_Route_When_Normalized_Then_VersionParametersAndCaseAreUnified(string method, string template, string expected) =>
        OpenApiContractCoverage.Normalize(method, template).ShouldBe(expected);

    [Fact]
    public void Given_Contract_When_ReadingForAService_Then_OnlyItsOperationsAreReturned()
    {
        var path = Path.Combine(Path.GetTempPath(), $"openapi-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(path, Yaml);
        try
        {
            var routes = OpenApiContractCoverage.ContractRoutes(path, "Patient");

            routes.ShouldBe(
                ["GET /api/patients/me/favorites", "POST /api/patients/me/favorites", "DELETE /api/patients/me/favorites/{}"],
                ignoreOrder: true);
            OpenApiContractCoverage.ContractRoutes(path, "Directory").ShouldBe(["GET /api/directory/search"]);
            OpenApiContractCoverage.ContractRoutes(path, "Gateway").ShouldBeEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Given_RealContract_When_ReadingForPatient_Then_RoutesAreFound()
    {
        var routes = OpenApiContractCoverage.ContractRoutes(OpenApiContractCoverage.FindOpenApiPath(), "Patient");

        routes.ShouldContain("GET /api/patients/me/favorites");
    }

    [Fact]
    public void Given_RouteInContractOrLegacyList_When_Verified_Then_NoFailure()
    {
        var result = OpenApiContractCoverage.Verify(
            new HashSet<string> { "GET /a", "GET /b" }, new HashSet<string> { "GET /a" }, ["GET /b"], legacyCeiling: 1);

        result.Failures.ShouldBeEmpty();
        Should.NotThrow(result.ThrowIfFailed);
    }

    [Fact]
    public void Given_ExposedRouteOutsideContractAndList_When_Verified_Then_Fails()
    {
        var result = OpenApiContractCoverage.Verify(
            new HashSet<string> { "GET /a", "GET /new" }, new HashSet<string> { "GET /a" }, [], legacyCeiling: 0);

        result.Failures.ShouldHaveSingleItem().ShouldContain("GET /new");
        Should.Throw<XunitException>(result.ThrowIfFailed);
    }

    [Fact]
    public void Given_LegacyLineNoLongerExposed_When_Verified_Then_Fails()
    {
        var result = OpenApiContractCoverage.Verify(new HashSet<string> { "GET /a" }, new HashSet<string>(), ["GET /a", "GET /gone"], legacyCeiling: 2);

        result.Failures.ShouldHaveSingleItem().ShouldContain("GET /gone");
    }

    [Fact]
    public void Given_UnsortedOrDuplicatedLegacyList_When_Verified_Then_Fails()
    {
        var exposed = new HashSet<string> { "GET /a", "GET /b" };

        OpenApiContractCoverage.Verify(exposed, new HashSet<string>(), ["GET /b", "GET /a"], legacyCeiling: 2).Failures
            .ShouldContain(failure => failure.Contains("not sorted"));
        OpenApiContractCoverage.Verify(exposed, new HashSet<string>(), ["GET /a", "GET /a", "GET /b"], legacyCeiling: 3).Failures
            .ShouldContain(failure => failure.Contains("duplicate"));
    }

    [Fact]
    public void Given_LegacyListLongerThanCeiling_When_Verified_Then_Fails()
    {
        var exposed = new HashSet<string> { "GET /a", "GET /b" };

        var result = OpenApiContractCoverage.Verify(exposed, new HashSet<string>(), ["GET /a", "GET /b"], legacyCeiling: 1);

        result.Failures.ShouldHaveSingleItem().ShouldContain("ceiling");
        OpenApiContractCoverage.Verify(exposed, new HashSet<string>(), ["GET /a", "GET /b"], legacyCeiling: 2).Failures.ShouldBeEmpty();
    }

    [Fact]
    public void Given_LiteralV2Route_When_ContractOnlyHasV1_Then_NotCovered()
    {
        var contract = new HashSet<string> { OpenApiContractCoverage.Normalize("GET", "/api/v1/patients") };
        var exposed = new HashSet<string> { OpenApiContractCoverage.Normalize("GET", "api/v2/patients") };

        var result = OpenApiContractCoverage.Verify(exposed, contract, [], legacyCeiling: 0);

        result.Failures.ShouldContain(failure => failure.Contains("GET /api/v2/patients"));
    }

    [Fact]
    public void Given_LiteralV2Route_When_ContractDeclaresV2_Then_Covered()
    {
        var contract = new HashSet<string> { OpenApiContractCoverage.Normalize("GET", "/api/v2/patients") };
        var exposed = new HashSet<string> { OpenApiContractCoverage.Normalize("GET", "api/v2/patients") };

        OpenApiContractCoverage.Verify(exposed, contract, [], legacyCeiling: 0).Failures.ShouldBeEmpty();
    }

    [Fact]
    public void Given_NoExposedRoute_When_Verified_Then_ThrowsBecauseTheCheckIsVacuous()
    {
        var result = OpenApiContractCoverage.Verify(new HashSet<string>(), new HashSet<string>(), [], legacyCeiling: 0);

        Should.Throw<XunitException>(result.ThrowIfFailed).Message.ShouldContain("vacuous");
    }

    [Fact]
    public void Given_LegacyFile_When_Read_Then_CommentsAndBlankLinesAreIgnored()
    {
        var path = Path.Combine(Path.GetTempPath(), $"legacy-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "# commentaire\n\nGET /a\n  POST /b  \n");
        try
        {
            OpenApiContractCoverage.ReadLegacyEndpoints(path).ShouldBe(["GET /a", "POST /b"]);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
