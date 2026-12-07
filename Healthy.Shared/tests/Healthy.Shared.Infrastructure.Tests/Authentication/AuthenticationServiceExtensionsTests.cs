using System.Security.Claims;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>
/// Enregistrement de l'authentification JWT : les politiques nommées existent toujours (les contrôleurs les référencent), mais le mode
/// permissif sans émetteur (<c>Authentication:Realms:*:Authority</c>) est réservé à l'environnement Development (REV-02-003).
/// </summary>
public class AuthenticationServiceExtensionsTests
{
    private static readonly string[] AllPolicies =
    [
        Policies.RequireAdmin, Policies.RequireDoctorOrNurse, Policies.RequireBillingStaff,
        Policies.RequireReceptionistOrAbove, Policies.RequireMedicalRecords, Policies.RequireStaffMember
    ];

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(name);
        return environment.Object;
    }

    private static ServiceProvider BuildProvider(string? authority, string environmentName, string? audience = "healthy-api")
    {
        // AN-07-09 : une Authority renseignée exige une Audience ; les tests la fournissent par défaut.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Realms:Professionals:Authority"] = authority,
                ["Authentication:Audience"] = audience
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKeycloakJwtAuthentication(configuration, Environment(environmentName));

        return services.BuildServiceProvider();
    }

    private static ClaimsPrincipal User(params string[] roles) =>
        new(new ClaimsIdentity(roles.Select(role => new Claim(ClaimTypes.Role, role)), authenticationType: "test"));

    /// <summary>REV-11-006 : l'ancienne clé <c>Authentication:Authority</c> (realm unique) est refusée au démarrage, dans tous les environnements.</summary>
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Given_ObsoleteAuthorityKey_When_Registering_Then_Throws(string environmentName)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Authority"] = "https://keycloak.test/realms/healthy",
                ["Authentication:Audience"] = "healthy-api"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        var exception = Should.Throw<InvalidOperationException>(
            () => services.AddKeycloakJwtAuthentication(configuration, Environment(environmentName)));

        exception.Message.ShouldContain("Authentication:Authority");
        exception.Message.ShouldContain("Authentication:Realms:Patients:Authority");
        exception.Message.ShouldContain("Authentication:Realms:Professionals:Authority");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyObsoleteAuthorityKey_When_RegisteringInDevelopment_Then_DoesNotThrow(string? obsolete)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:Authority"] = obsolete })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        Should.NotThrow(() => services.AddKeycloakJwtAuthentication(configuration, Environment(Environments.Development)));
    }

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

        exception.Message.ShouldContain("At least one token issuer is required outside Development");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Given_AuthorityOutsideDevelopment_When_Registering_Then_DoesNotThrow(string environmentName)
    {
        Should.NotThrow(() => BuildProvider("https://keycloak.test/realms/healthy", environmentName));
    }

    /// <summary>
    /// AN-07-09 : une <c>Authority</c> renseignée sans <c>Audience</c> fait échouer le démarrage, quel que soit l'environnement.
    /// </summary>
    [Theory]
    [InlineData("Development", null)]
    [InlineData("Development", "")]
    [InlineData("Production", "   ")]
    [InlineData("Staging", null)]
    public void Given_AuthorityWithoutAudience_When_Registering_Then_Throws(string environmentName, string? audience)
    {
        var exception = Should.Throw<InvalidOperationException>(
            () => BuildProvider("https://keycloak.test/realms/healthy", environmentName, audience));

        exception.Message.ShouldContain("Authentication:Audience is required when a token issuer is set");
    }

    /// <summary>
    /// Fige la validation du jeton (REV-08-001) : sans elle, une régression désactivant la validation de l'audience (AN-07-09),
    /// de l'émetteur ou de la durée de vie resterait verte.
    /// </summary>
    [Fact]
    public void Given_AuthorityAndAudience_When_Registering_Then_JwtBearerValidatesAudienceIssuerAndLifetime()
    {
        using var provider = BuildProvider("https://keycloak.test/realms/healthy", Environments.Production, " healthy-api ");

        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(AuthenticationServiceExtensions.ProfessionalsScheme);

        options.Audience.ShouldBe("healthy-api");
        options.TokenValidationParameters.ValidateAudience.ShouldBeTrue();
        options.TokenValidationParameters.ValidAudience.ShouldBe("healthy-api");
        options.TokenValidationParameters.ValidateIssuer.ShouldBeTrue();
        options.TokenValidationParameters.ValidateLifetime.ShouldBeTrue();
    }

    /// <summary>
    /// Authentifie une requête fictive avec le schéma par défaut du fournisseur (schéma <c>Development</c> en D2) et renvoie l'utilisateur obtenu.
    /// </summary>
    private static async Task<ClaimsPrincipal> AuthenticateDefaultSchemeAsync(ServiceProvider provider)
    {
        var context = new DefaultHttpContext { RequestServices = provider };
        var result = await context.RequestServices.GetRequiredService<IAuthenticationService>().AuthenticateAsync(context, scheme: null);

        result.Succeeded.ShouldBeTrue("the development scheme must authenticate every request");
        return result.Principal!;
    }

    private static ServiceProvider BuildDevelopmentProvider(string? roles, bool keyPresent = true)
    {
        var settings = new Dictionary<string, string?> { ["Authentication:Realms:Professionals:Authority"] = null };
        if (keyPresent)
            settings["Authentication:Development:Roles"] = roles;

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKeycloakJwtAuthentication(configuration, Environment(Environments.Development));
        return services.BuildServiceProvider();
    }

    // Adaptation (règle 5 de CLAUDE.md) de Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsAllowed :
    // D1/D2 suppriment les policies permissives ; un utilisateur anonyme est désormais refusé et l'identité de développement
    // (rôles configurés, défaut admin) est évaluée par les policies réelles.
    [Fact]
    public async Task Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsDeniedAndDevelopmentIdentityIsUsed()
    {
        using var provider = BuildDevelopmentProvider(roles: "receptionist");
        var authorization = provider.GetRequiredService<IAuthorizationService>();

        foreach (var name in AllPolicies)
            (await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, name)).Succeeded.ShouldBeFalse($"{name}: anonymous");

        var developmentUser = await AuthenticateDefaultSchemeAsync(provider);
        developmentUser.Identity!.IsAuthenticated.ShouldBeTrue();
        developmentUser.Identity.Name.ShouldBe("development-user");
        (await authorization.AuthorizeAsync(developmentUser, null, Policies.RequireReceptionistOrAbove)).Succeeded.ShouldBeTrue();
        (await authorization.AuthorizeAsync(developmentUser, null, Policies.RequireBillingStaff)).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoAuthorityInDevelopment_When_ResolvingFallbackPolicy_Then_AuthenticatedUserRequired()
    {
        using var provider = BuildProvider(null, Environments.Development);

        var fallback = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetFallbackPolicyAsync();

        fallback.ShouldNotBeNull();
        fallback.Requirements.ShouldContain(r => r is DenyAnonymousAuthorizationRequirement);
    }

    // Matrice de SECURITE.md § 3 : pour chaque rôle configuré, les policies autorisées et refusées.
    public static IEnumerable<object[]> DevelopmentRoleMatrix() =>
    [
        [Roles.Admin, new[] { Policies.RequireAdmin, Policies.RequireBillingStaff, Policies.RequireReceptionistOrAbove, Policies.RequireMedicalRecords, Policies.RequireStaffMember }],
        [Roles.Doctor, new[] { Policies.RequireDoctorOrNurse, Policies.RequireReceptionistOrAbove, Policies.RequireMedicalRecords, Policies.RequireStaffMember }],
        [Roles.Nurse, new[] { Policies.RequireDoctorOrNurse, Policies.RequireReceptionistOrAbove, Policies.RequireMedicalRecords, Policies.RequireStaffMember }],
        [Roles.Receptionist, new[] { Policies.RequireReceptionistOrAbove, Policies.RequireStaffMember }],
        [Roles.BillingStaff, new[] { Policies.RequireBillingStaff, Policies.RequireStaffMember }],
        [Roles.User, Array.Empty<string>()]
    ];

    [Theory]
    [MemberData(nameof(DevelopmentRoleMatrix))]
    public async Task Given_DevelopmentRole_When_EvaluatingPolicies_Then_OnlyExpectedPoliciesSucceed(string role, string[] allowed)
    {
        using var provider = BuildDevelopmentProvider(role);
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var developmentUser = await AuthenticateDefaultSchemeAsync(provider);

        foreach (var name in AllPolicies)
            (await authorization.AuthorizeAsync(developmentUser, null, name)).Succeeded.ShouldBe(allowed.Contains(name), $"{role} on {name}");
    }

    [Theory]
    [InlineData(Roles.Admin, true)]
    [InlineData(Roles.Doctor, true)]
    [InlineData(Roles.Nurse, true)]
    [InlineData(Roles.Receptionist, true)]
    [InlineData(Roles.BillingStaff, true)]
    [InlineData(Roles.User, false)]
    public async Task Given_RoleInKeycloakMode_When_EvaluatingRequireStaffMember_Then_StaffOnly(string role, bool expected)
    {
        using var provider = BuildProvider("https://keycloak.test/realms/healthy", Environments.Production);
        var authorization = provider.GetRequiredService<IAuthorizationService>();

        (await authorization.AuthorizeAsync(User(role), null, Policies.RequireStaffMember)).Succeeded.ShouldBe(expected);
    }

    // Format de Authentication:Development:Roles (SECURITE.md § 5, REV-03-002 / REV-03-009).
    [Theory]
    [InlineData("doctor", new[] { "doctor" })]
    [InlineData("doctor,nurse", new[] { "doctor", "nurse" })]
    [InlineData(" doctor , nurse ,  billing_staff ", new[] { "doctor", "nurse", "billing_staff" })]
    [InlineData("doctor,,nurse,", new[] { "doctor", "nurse" })]
    [InlineData(null, new[] { "admin" })]
    [InlineData("", new[] { "admin" })]
    [InlineData("   ", new[] { "admin" })]
    [InlineData(" , ", new[] { "admin" })]
    public async Task Given_RolesConfigurationFormat_When_Authenticating_Then_RoleClaimsMatch(string? configured, string[] expectedRoles)
    {
        using var provider = BuildDevelopmentProvider(configured);

        var developmentUser = await AuthenticateDefaultSchemeAsync(provider);

        developmentUser.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ShouldBe(expectedRoles);
    }

    [Fact]
    public async Task Given_RolesKeyAbsent_When_Authenticating_Then_DefaultsToAdmin()
    {
        using var provider = BuildDevelopmentProvider(roles: null, keyPresent: false);

        var developmentUser = await AuthenticateDefaultSchemeAsync(provider);

        developmentUser.IsInRole(Roles.Admin).ShouldBeTrue();
        developmentUser.Claims.Count(c => c.Type == ClaimTypes.Role).ShouldBe(1);
    }

    [Fact]
    public async Task Given_AuthorityInDevelopment_When_ResolvingDefaultScheme_Then_JwtBearerIsKept()
    {
        using var provider = BuildProvider("https://keycloak.test/realms/healthy", Environments.Development);

        var scheme = await provider.GetRequiredService<IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync();

        scheme.ShouldNotBeNull();
        scheme.Name.ShouldBe("Bearer");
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
