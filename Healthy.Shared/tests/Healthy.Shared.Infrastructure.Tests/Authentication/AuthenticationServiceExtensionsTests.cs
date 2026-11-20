using System.Security.Claims;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>
/// Enregistrement de l'authentification JWT : les politiques nommées existent toujours (les contrôleurs les référencent), mais le mode
/// permissif sans <c>Authentication:Authority</c> est réservé à l'environnement Development (REV-02-003).
/// </summary>
public class AuthenticationServiceExtensionsTests
{
    private static readonly string[] AllPolicies =
    [
        Policies.RequireAdmin, Policies.RequireDoctorOrNurse, Policies.RequireBillingStaff,
        Policies.RequireReceptionistOrAbove, Policies.RequireMedicalRecords
    ];

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(name);
        return environment.Object;
    }

    private static ServiceProvider BuildProvider(string? authority, string environmentName)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:Authority"] = authority })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKeycloakJwtAuthentication(configuration, Environment(environmentName));

        return services.BuildServiceProvider();
    }

    private static ClaimsPrincipal User(params string[] roles) =>
        new(new ClaimsIdentity(roles.Select(role => new Claim(ClaimTypes.Role, role)), authenticationType: "test"));

    public static IEnumerable<object?[]> AuthorityInDevelopment() =>
    [
        [null],
        [""],
        ["   "],
        ["https://keycloak.test/realms/healthy"]
    ];

    [Theory]
    [MemberData(nameof(AuthorityInDevelopment))]
    public async Task Given_AnyAuthorityConfigurationInDevelopment_When_ResolvingPolicies_Then_AllPoliciesAreRegistered(string? authority)
    {
        var provider = BuildProvider(authority, Environments.Development).GetRequiredService<IAuthorizationPolicyProvider>();

        foreach (var name in AllPolicies)
            (await provider.GetPolicyAsync(name)).ShouldNotBeNull(name);
    }

    [Theory]
    [InlineData("Production", null)]
    [InlineData("Production", "")]
    [InlineData("Staging", "   ")]
    [InlineData("Testing", null)]
    [InlineData("", null)]
    public void Given_NoAuthorityOutsideDevelopment_When_Registering_Then_Throws(string environmentName, string? authority)
    {
        var exception = Should.Throw<InvalidOperationException>(() => BuildProvider(authority, environmentName));

        exception.Message.ShouldContain("Authentication:Authority is required outside Development");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Given_AuthorityOutsideDevelopment_When_Registering_Then_DoesNotThrow(string environmentName)
    {
        Should.NotThrow(() => BuildProvider("https://keycloak.test/realms/healthy", environmentName));
    }

    [Fact]
    public async Task Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsAllowed()
    {
        var authorization = BuildProvider(null, Environments.Development).GetRequiredService<IAuthorizationService>();

        foreach (var name in AllPolicies)
            (await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, name)).Succeeded.ShouldBeTrue(name);
    }

    [Fact]
    public async Task Given_Authority_When_EvaluatingPolicy_Then_RoleRequired()
    {
        var authorization = BuildProvider("https://keycloak.test/realms/healthy", Environments.Production).GetRequiredService<IAuthorizationService>();

        // Un utilisateur authentifié sans rôle, ou anonyme, est refusé ; seul le rôle attendu est accepté.
        foreach (var name in AllPolicies)
        {
            (await authorization.AuthorizeAsync(User(), null, name)).Succeeded.ShouldBeFalse($"{name}: authenticated user without role");
            (await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, name)).Succeeded.ShouldBeFalse($"{name}: anonymous user");
        }

        (await authorization.AuthorizeAsync(User(Roles.Admin), null, Policies.RequireAdmin)).Succeeded.ShouldBeTrue();
        (await authorization.AuthorizeAsync(User(Roles.Receptionist), null, Policies.RequireAdmin)).Succeeded.ShouldBeFalse();
        (await authorization.AuthorizeAsync(User(Roles.Receptionist), null, Policies.RequireReceptionistOrAbove)).Succeeded.ShouldBeTrue();
        (await authorization.AuthorizeAsync(User(Roles.Receptionist), null, Policies.RequireMedicalRecords)).Succeeded.ShouldBeFalse();
    }
}
