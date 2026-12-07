using System.Reflection;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Contracts;
using Healthy.Shared.Web.Tests.Contracts.PolicyFixture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit.Sdk;

namespace Healthy.Shared.Web.Tests.Contracts;

/// <summary>
/// D10 (CT-11-013) : pour chaque route exposée présente au contrat, la politique de l'action doit être égale à son <c>x-policy</c> ; une route de la liste figée est exclue.
/// Prouvé sur une API de test (contrôleurs et API minimale) : une politique différente, absente, ou une anonymat mal déclaré fait échouer la vérification en nommant la route.
/// </summary>
public sealed class PolicyCoverageTests : IDisposable
{
    private const string Service = "Fixture";

    private const string Yaml = """
        openapi: 3.1.0
        paths:
          /api/v1/fixture/patient-self:
            get:
              operationId: fixturePatientSelf
              x-service: Fixture
              x-policy: POL-120
          /api/v1/fixture/public:
            get:
              operationId: fixturePublic
              x-service: Fixture
              x-policy: POL-100
          /api/v1/fixture/agenda:
            get:
              operationId: fixtureAgenda
              x-service: Fixture
              x-policy: POL-153
          /api/v1/fixture/other-service:
            get:
              operationId: fixtureOtherService
              x-service: Elsewhere
              x-policy: POL-120
        """;

    private readonly string _contractPath = Path.Combine(Path.GetTempPath(), $"openapi-policies-{Guid.NewGuid():N}.yaml");

    public PolicyCoverageTests() => File.WriteAllText(_contractPath, Yaml);

    public void Dispose() => File.Delete(_contractPath);


    private sealed class TypesPart(params Type[] types) : ApplicationPart, IApplicationPartTypeProvider
    {
        public override string Name => "policy-coverage-fixture";

        public IEnumerable<TypeInfo> Types => types.Select(t => t.GetTypeInfo());
    }

    private IReadOnlyList<string> Verify(Type[] controllers, Action<WebApplication>? mapMinimal = null, IReadOnlyList<string>? legacy = null, IReadOnlyList<string>? legacyPolicies = null, int legacyPoliciesCeiling = 0)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().ConfigureApplicationPartManager(manager =>
        {
            manager.ApplicationParts.Clear();
            manager.ApplicationParts.Add(new TypesPart(controllers));
        });
        var app = builder.Build();
        app.MapControllers();
        mapMinimal?.Invoke(app);

        return OpenApiContractCoverage.VerifyPolicies(app, _contractPath, Service, legacy ?? [], legacyPolicies ?? [], legacyPoliciesCeiling);
    }

    // --- Cas ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Given_ActionsWithThePolicyOfTheContract_When_Verified_Then_NoFailure() =>
        Verify([typeof(GoodController)]).ShouldBeEmpty();

    [Fact]
    public void Given_ControllerLevelAuthorizeWithoutPolicyAndActionPolicyEqualToContract_When_Verified_Then_NoFailure() =>
        Verify([typeof(ControllerLevelAuthorizeController)]).ShouldBeEmpty();

    [Fact]
    public void Given_MinimalApiWithThePolicyOfTheContract_When_Verified_Then_NoFailure() =>
        Verify([], app => app.MapGet("/api/v1/fixture/patient-self", () => "ok").RequireAuthorization(Policies.PatientSelf)).ShouldBeEmpty();

    [Fact]
    public void Given_ActionWithAnotherPolicy_When_Verified_Then_FailsNamingTheRouteAndBothPolicies()
    {
        var failures = Verify([typeof(WrongPolicyController)]);

        var failure = failures.ShouldHaveSingleItem();
        failure.ShouldContain("GET /api/fixture/patient-self");
        failure.ShouldContain("POL-111");
        failure.ShouldContain("POL-120");
    }

    [Fact]
    public void Given_ActionWithoutPolicy_When_Verified_Then_FailsNamingTheRoute() =>
        Verify([typeof(NoPolicyController)]).ShouldHaveSingleItem().ShouldContain("GET /api/fixture/patient-self");

    [Fact]
    public void Given_AuthorizeWithoutPolicy_When_Verified_Then_Fails() =>
        Verify([typeof(PlainAuthorizeController)]).ShouldHaveSingleItem().ShouldContain("GET /api/fixture/patient-self");

    [Fact]
    public void Given_LegacyPolicyOnAContractRoute_When_Verified_Then_Fails() =>
        Verify([typeof(LegacyPolicyController)]).ShouldHaveSingleItem().ShouldContain("RequireAdmin");

    [Fact]
    public void Given_PublicRouteWithoutAllowAnonymous_When_Verified_Then_Fails() =>
        Verify([typeof(PublicWithoutAnonymousController)]).ShouldHaveSingleItem().ShouldContain("GET /api/fixture/public");

    [Fact]
    public void Given_PublicRouteWithAllowAnonymousAndNoPolicyAttribute_When_Verified_Then_NoFailure() =>
        Verify([typeof(PublicWithoutPolicyController)]).ShouldBeEmpty();

    [Fact]
    public void Given_PublicRouteWithAllowAnonymousAndAnotherPolicy_When_Verified_Then_Fails() =>
        Verify([typeof(AnonymousWithWrongPolicyController)]).ShouldHaveSingleItem().ShouldContain("POL-111");

    [Fact]
    public void Given_AllowAnonymousOnAProtectedRoute_When_Verified_Then_Fails() =>
        Verify([typeof(AnonymousOnProtectedRouteController)]).ShouldHaveSingleItem().ShouldContain("AllowAnonymous");

    [Fact]
    public void Given_RouteOfTheLegacyList_When_Verified_Then_ItIsExcluded() =>
        Verify([typeof(LegacyPolicyController)], legacy: ["GET /api/fixture/patient-self"]).ShouldBeEmpty();

    [Fact]
    public void Given_RouteOwnedByAnotherService_When_Verified_Then_ItIsNotChecked() =>
        Verify([typeof(OtherServiceRouteController)]).ShouldBeEmpty();

    [Fact]
    public void Given_RouteOfTheLegacyPoliciesList_When_ItsPolicyDiffersFromTheContract_Then_ItPasses() =>
        Verify([typeof(LegacyPolicyController)], legacyPolicies: ["GET /api/fixture/patient-self"], legacyPoliciesCeiling: 1).ShouldBeEmpty();

    [Fact]
    public void Given_SameRouteNotInTheLegacyPoliciesList_When_ItsPolicyDiffers_Then_ItFails() =>
        Verify([typeof(LegacyPolicyController)], legacyPolicies: [], legacyPoliciesCeiling: 1).ShouldHaveSingleItem().ShouldContain("GET /api/fixture/patient-self");

    [Fact]
    public void Given_LegacyPoliciesEntryNotExposed_When_Verified_Then_FailsAsDeadEntry()
    {
        var failures = Verify([typeof(GoodController)], legacyPolicies: ["GET /api/fixture/ghost"], legacyPoliciesCeiling: 1);

        failures.ShouldHaveSingleItem().ShouldContain("GET /api/fixture/ghost");
    }

    [Fact]
    public void Given_LegacyPoliciesEntryExposedButAbsentFromTheContract_When_Verified_Then_FailsAsDeadEntry()
    {
        var failures = Verify([typeof(GoodController)], app => app.MapGet("/api/v1/fixture/not-in-contract", () => "ok"), legacyPolicies: ["GET /api/fixture/not-in-contract"], legacyPoliciesCeiling: 1);

        failures.ShouldHaveSingleItem().ShouldContain("GET /api/fixture/not-in-contract");
    }

    [Fact]
    public void Given_LegacyPoliciesEntryWhoseRouteNowMatchesItsPolicy_When_Verified_Then_StillPasses() =>
        Verify([typeof(GoodController)], legacyPolicies: ["GET /api/fixture/patient-self"], legacyPoliciesCeiling: 1).ShouldBeEmpty();

    [Fact]
    public void Given_LegacyPoliciesListAboveCeilingUnsortedOrDuplicated_When_Verified_Then_Fails()
    {
        var controllers = new[] { typeof(LegacyPolicyController), typeof(OtherLegacyController) };

        Verify(controllers, legacyPolicies: ["GET /api/fixture/agenda", "GET /api/fixture/patient-self"], legacyPoliciesCeiling: 1)
            .ShouldContain(failure => failure.Contains("ceiling"));
        Verify(controllers, legacyPolicies: ["GET /api/fixture/patient-self", "GET /api/fixture/agenda"], legacyPoliciesCeiling: 2)
            .ShouldContain(failure => failure.Contains("not sorted"));
        Verify(controllers, legacyPolicies: ["GET /api/fixture/agenda", "GET /api/fixture/agenda", "GET /api/fixture/patient-self"], legacyPoliciesCeiling: 3)
            .ShouldContain(failure => failure.Contains("duplicate"));
    }

    [Fact]
    public void Given_PolicyFailures_When_AddedToTheResult_Then_ThrowIfFailedListsThem()
    {
        var result = new ContractCoverageResult(1, []).WithFailures(Verify([typeof(WrongPolicyController)]));

        Should.Throw<XunitException>(result.ThrowIfFailed).Message.ShouldContain("POL-120");
    }

    // --- Contrat réel -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Given_RealContract_When_ReadingPolicies_Then_EveryOperationHasAPolicyWithAConstantInPolicies()
    {
        var path = OpenApiContractCoverage.FindOpenApiPath();

        OpenApiContractCoverage.OperationsWithoutPolicy(path).ShouldBeEmpty("every operation of openapi.yaml must carry an x-policy");

        var constants = typeof(Policies).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .Where(value => value.StartsWith("POL-", StringComparison.Ordinal))
            .ToHashSet();
        var declared = OpenApiContractCoverage.ContractPolicyIds(path);

        declared.ShouldNotBeEmpty();
        declared.Where(id => !constants.Contains(id)).ShouldBeEmpty("every x-policy of openapi.yaml needs a constant in Policies");
    }
}
