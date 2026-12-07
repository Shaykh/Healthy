using System.Security.Claims;
using System.Text.Json;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authorization;

/// <summary>
/// D8 (CT-11-011) : catalogue POL-100 à POL-193 de <c>docs/cadrage/HEALTHY-Securite.md</c> § 4. Pour chaque politique : rôles de realm acceptés, rôles d'établissement
/// acceptés (dans l'établissement actif), anonyme et utilisateur authentifié quelconque. Les politiques héritées (POL-001 à POL-006) ont leurs propres tests.
/// </summary>
public sealed class PolicyCatalogueTests
{
    private static readonly Guid EstablishmentA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid EstablishmentB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <param name="Id">Identifiant de la politique (valeur de la constante).</param>
    /// <param name="RealmRoles">Rôles de realm acceptés (sans établissement).</param>
    /// <param name="EstablishmentRoles">Rôles acceptés dans l'établissement actif.</param>
    /// <param name="AnyUser">Tout utilisateur authentifié est accepté (POL-102).</param>
    /// <param name="AnonymousAllowed">L'anonyme est accepté (POL-100, POL-101).</param>
    public sealed record Spec(string Id, string Name, string[] RealmRoles, string[] EstablishmentRoles, bool AnyUser = false, bool AnonymousAllowed = false);

    public static readonly Spec[] Catalogue =
    [
        new("POL-100", nameof(Policies.Public), [], [], AnonymousAllowed: true),
        new("POL-101", nameof(Policies.ProviderWebhook), [], [], AnonymousAllowed: true),
        new("POL-102", nameof(Policies.AuthenticatedSelf), [], [], AnyUser: true),
        new("POL-110", nameof(Policies.CreateEstablishment), ["professional"], []),
        new("POL-111", nameof(Policies.ManageEstablishment), [], ["establishment_admin"]),
        new("POL-120", nameof(Policies.PatientSelf), ["patient"], []),
        new("POL-130", nameof(Policies.ReadEstablishmentPatients), [], ["practitioner", "replacement", "secretary", "reception"]),
        new("POL-131", nameof(Policies.RegisterEstablishmentPatient), [], ["secretary", "reception"]),
        new("POL-140", nameof(Policies.ProfessionalSelf), ["professional"], []),
        new("POL-141", nameof(Policies.ManageActs), [], ["practitioner", "establishment_admin"]),
        new("POL-150", nameof(Policies.BookAppointment), ["patient"], ["secretary", "reception"]),
        new("POL-151", nameof(Policies.ReadAppointment), ["patient"], ["practitioner", "replacement", "secretary", "reception", "establishment_admin"]),
        new("POL-152", nameof(Policies.ChangeAppointment), ["patient"], ["practitioner", "replacement", "secretary", "reception"]),
        new("POL-153", nameof(Policies.ReadAgenda), [], ["practitioner", "replacement", "secretary", "reception", "establishment_admin"]),
        new("POL-154", nameof(Policies.ManageAvailability), [], ["practitioner", "secretary", "establishment_admin"]),
        new("POL-155", nameof(Policies.ManageReception), [], ["reception", "secretary"]),
        new("POL-156", nameof(Policies.ConductAppointment), [], ["practitioner", "replacement"]),
        new("POL-160", nameof(Policies.PayAppointment), ["patient"], []),
        new("POL-161", nameof(Policies.ReadPayment), ["patient"], ["establishment_billing", "establishment_admin"]),
        new("POL-162", nameof(Policies.ManagePayments), [], ["establishment_billing", "establishment_admin"]),
        new("POL-170", nameof(Policies.ManageBilling), [], ["establishment_billing", "reception", "establishment_admin"]),
        new("POL-190", nameof(Policies.VerifyAccounts), ["verifier", "platform_admin"], []),
        new("POL-191", nameof(Policies.ReadVerificationDocument), ["verifier", "platform_admin", "professional"], []),
        new("POL-192", nameof(Policies.AdministerPlatform), ["platform_admin"], []),
        new("POL-193", nameof(Policies.SupportAccounts), ["support", "platform_admin"], []),
    ];

    private static readonly string[] AllEstablishmentRoles =
        ["practitioner", "replacement", "secretary", "reception", "establishment_billing", "establishment_admin"];

    private static readonly string[] AllRealmRoles =
        ["patient", "professional", "platform_admin", "verifier", "support", "moderator"];

    public static IEnumerable<object[]> Policies_() => Catalogue.Select(spec => new object[] { spec.Id });

    private static Spec SpecOf(string id) => Catalogue.Single(s => s.Id == id);

    private static (ServiceProvider Provider, EstablishmentContext Context) Build()
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(Environments.Development);
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddKeycloakJwtAuthentication(configuration, environment.Object);
        var provider = services.BuildServiceProvider();
        return (provider, provider.GetRequiredService<EstablishmentContext>());
    }

    private static ClaimsPrincipal User(IEnumerable<string> realmRoles, params (Guid Id, string[] Roles)[] memberships)
    {
        var claims = realmRoles.Select(role => new Claim(ClaimTypes.Role, role)).ToList();
        if (memberships.Length > 0)
            claims.Add(new Claim(EstablishmentClaims.ClaimType, JsonSerializer.Serialize(memberships.Select(m => new { id = m.Id, roles = m.Roles })), "JSON"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test", ClaimTypes.Name, ClaimTypes.Role));
    }

    private static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

    /// <summary>Évalue la politique comme le middleware d'autorisation : succès, <c>Challenge</c> (401) ou <c>Forbid</c> (403).</summary>
    private static async Task<PolicyAuthorizationStatus> EvaluateAsync(ServiceProvider provider, string policyId, ClaimsPrincipal user)
    {
        var policy = (await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(policyId))!;
        policy.ShouldNotBeNull(policyId);
        var context = new DefaultHttpContext { User = user, RequestServices = provider };
        var authentication = user.Identity!.IsAuthenticated
            ? AuthenticateResult.Success(new AuthenticationTicket(user, "test"))
            : AuthenticateResult.NoResult();
        var result = await provider.GetRequiredService<IPolicyEvaluator>().AuthorizeAsync(policy, authentication, context, resource: null);
        return result.Succeeded ? PolicyAuthorizationStatus.Success : result.Challenged ? PolicyAuthorizationStatus.Challenge : PolicyAuthorizationStatus.Forbid;
    }

    private enum PolicyAuthorizationStatus { Success, Challenge, Forbid }

    [Fact]
    public void Given_Catalogue_When_ComparingConstantsToIds_Then_EveryConstantValueIsItsPolicyIdentifier()
    {
        foreach (var spec in Catalogue)
        {
            var constant = typeof(Healthy.Shared.Infrastructure.Authorization.Policies).GetField(spec.Name);
            constant.ShouldNotBeNull(spec.Name);
            constant!.GetRawConstantValue().ShouldBe(spec.Id, spec.Name);
        }

        Catalogue.Select(s => s.Id).Distinct().Count().ShouldBe(Catalogue.Length);
    }

    [Theory]
    [MemberData(nameof(Policies_))]
    public async Task Given_RealmRole_When_Evaluating_Then_AcceptedOnlyForTheRolesOfThePolicy(string id)
    {
        var spec = SpecOf(id);
        var (provider, context) = Build();
        using var _ = context.Use(EstablishmentA);

        foreach (var role in AllRealmRoles)
        {
            // Un rôle de realm seul, sans établissement : accepté si et seulement si la politique l'accepte comme rôle de realm.
            var expected = spec.AnyUser || spec.AnonymousAllowed || spec.RealmRoles.Contains(role);
            var status = await EvaluateAsync(provider, id, User([role]));
            (status == PolicyAuthorizationStatus.Success).ShouldBe(expected, $"{id} with realm role '{role}'");
            if (!expected)
                status.ShouldBe(PolicyAuthorizationStatus.Forbid, $"{id} with realm role '{role}'");
        }
    }

    [Theory]
    [MemberData(nameof(Policies_))]
    public async Task Given_EstablishmentRoleInActiveEstablishment_When_Evaluating_Then_AcceptedOnlyForTheRolesOfThePolicy(string id)
    {
        var spec = SpecOf(id);
        var (provider, context) = Build();
        using var _ = context.Use(EstablishmentA);

        foreach (var role in AllEstablishmentRoles)
        {
            var expected = spec.AnyUser || spec.AnonymousAllowed || spec.EstablishmentRoles.Contains(role);
            var status = await EvaluateAsync(provider, id, User([], (EstablishmentA, [role])));
            (status == PolicyAuthorizationStatus.Success).ShouldBe(expected, $"{id} with establishment role '{role}'");
        }
    }

    [Theory]
    [MemberData(nameof(Policies_))]
    public async Task Given_RoleHeldInAnotherEstablishmentOnly_When_Evaluating_Then_Refused(string id)
    {
        var spec = SpecOf(id);
        if (spec.AnyUser || spec.AnonymousAllowed || spec.EstablishmentRoles.Length == 0)
            return;

        var (provider, context) = Build();
        var user = User([], (EstablishmentB, spec.EstablishmentRoles));

        using (context.Use(EstablishmentA))
            (await EvaluateAsync(provider, id, user)).ShouldBe(PolicyAuthorizationStatus.Forbid, $"{id}: role held in B, active A");
        using (context.Use(EstablishmentB))
            (await EvaluateAsync(provider, id, user)).ShouldBe(PolicyAuthorizationStatus.Success, $"{id}: role held in B, active B");
    }

    [Theory]
    [MemberData(nameof(Policies_))]
    public async Task Given_NoActiveEstablishment_When_Evaluating_Then_EstablishmentRolesAreRefused(string id)
    {
        var spec = SpecOf(id);
        if (spec.AnyUser || spec.AnonymousAllowed || spec.EstablishmentRoles.Length == 0)
            return;

        var (provider, context) = Build();
        var user = User([], (EstablishmentA, spec.EstablishmentRoles));

        using (context.Use(establishmentId: null))
            (await EvaluateAsync(provider, id, user)).ShouldBe(PolicyAuthorizationStatus.Forbid, $"{id}: no active establishment");
    }

    [Theory]
    [MemberData(nameof(Policies_))]
    public async Task Given_AnonymousUser_When_Evaluating_Then_ChallengedExceptForPublicPolicies(string id)
    {
        var spec = SpecOf(id);
        var (provider, context) = Build();
        using var _ = context.Use(EstablishmentA);

        var status = await EvaluateAsync(provider, id, Anonymous());

        status.ShouldBe(spec.AnonymousAllowed ? PolicyAuthorizationStatus.Success : PolicyAuthorizationStatus.Challenge, id);
    }

    [Theory]
    [MemberData(nameof(Policies_))]
    public async Task Given_AuthenticatedUserWithoutAnyRole_When_Evaluating_Then_ForbiddenUnlessAnyUserPolicy(string id)
    {
        var spec = SpecOf(id);
        var (provider, context) = Build();
        using var _ = context.Use(EstablishmentA);

        var status = await EvaluateAsync(provider, id, User([]));

        status.ShouldBe(spec.AnyUser || spec.AnonymousAllowed ? PolicyAuthorizationStatus.Success : PolicyAuthorizationStatus.Forbid, id);
    }

    [Fact]
    public async Task Given_UserHoldingEstablishmentRoleNameAsRealmRole_When_Evaluating_Then_NoEstablishmentAccess()
    {
        // Un rôle d'établissement ne vient que du claim establishments : le même nom en rôle de realm n'ouvre pas la politique.
        var (provider, context) = Build();
        using var _ = context.Use(EstablishmentA);

        (await EvaluateAsync(provider, "POL-111", User(["establishment_admin"]))).ShouldBe(PolicyAuthorizationStatus.Forbid);
    }

    [Fact]
    public async Task Given_MixedPolicyAndBothKindsOfRole_When_Evaluating_Then_EitherSuffices()
    {
        // POL-150 : patient (realm) ou secrétariat (établissement actif).
        var (provider, context) = Build();
        using var _ = context.Use(EstablishmentA);

        (await EvaluateAsync(provider, "POL-150", User(["patient"]))).ShouldBe(PolicyAuthorizationStatus.Success);
        (await EvaluateAsync(provider, "POL-150", User([], (EstablishmentA, ["secretary"])))).ShouldBe(PolicyAuthorizationStatus.Success);
        (await EvaluateAsync(provider, "POL-150", User(["professional"], (EstablishmentA, ["practitioner"])))).ShouldBe(PolicyAuthorizationStatus.Forbid);
    }

    [Fact]
    public async Task Given_LegacyPolicies_When_ResolvingAfterTheCatalogue_Then_StillRegisteredUnderTheirOwnNames()
    {
        var (provider, _) = Build();
        var policies = provider.GetRequiredService<IAuthorizationPolicyProvider>();

        foreach (var name in new[] { "RequireAdmin", "RequireDoctorOrNurse", "RequireBillingStaff", "RequireReceptionistOrAbove", "RequireMedicalRecords", "RequireStaffMember" })
            (await policies.GetPolicyAsync(name)).ShouldNotBeNull(name);
    }
}
