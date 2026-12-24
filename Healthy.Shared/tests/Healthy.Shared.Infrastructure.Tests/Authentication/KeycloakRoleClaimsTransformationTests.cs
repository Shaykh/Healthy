using System.Security.Claims;
using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>D5, D7 : la transformation conserve la lecture des rôles Keycloak et ne retient que les rôles de plateforme connus dans <c>platform_roles</c>.</summary>
public sealed class KeycloakRoleClaimsTransformationTests
{
    private static KeycloakRoleClaimsTransformation Build() =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:Audience"] = "healthy-api" }).Build(),
            NullLogger<KeycloakRoleClaimsTransformation>.Instance);

    private static ClaimsPrincipal User(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "test", nameType: ClaimTypes.Name, roleType: ClaimTypes.Role));

    [Fact]
    public async Task Given_RealmAccessRoles_When_Transforming_Then_RoleClaimsAreAdded()
    {
        var principal = User(new Claim("realm_access", """{"roles":["patient","offline_access"]}"""));

        var result = await Build().TransformAsync(principal);

        result.FindAll(ClaimTypes.Role).Select(c => c.Value).ShouldBe(["patient", "offline_access"], ignoreOrder: true);
    }

    [Fact]
    public async Task Given_PlatformRolesWithUnknownValues_When_Transforming_Then_UnknownValuesAreDropped()
    {
        var principal = User(
            new Claim("platform_roles", "professional"),
            new Claim("platform_roles", "verifier"),
            new Claim("platform_roles", "doctor"),
            new Claim("platform_roles", "moderator"));

        var result = await Build().TransformAsync(principal);

        result.FindAll("platform_roles").Select(c => c.Value).ShouldBe(["verifier", "moderator"], ignoreOrder: true);
        result.IsInRole("verifier").ShouldBeTrue();
        result.IsInRole("professional").ShouldBeFalse();
        result.IsInRole("doctor").ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TransformationApplied_When_AppliedAgain_Then_ClaimsAreNotDuplicated()
    {
        var transformation = Build();
        var principal = User(new Claim("platform_roles", "support"), new Claim("platform_roles", "other"));

        await transformation.TransformAsync(principal);
        await transformation.TransformAsync(principal);

        principal.FindAll("platform_roles").Count().ShouldBe(1);
        principal.FindAll(ClaimTypes.Role).Count().ShouldBe(1);
    }

    [Fact]
    public async Task Given_AnonymousUser_When_Transforming_Then_Unchanged()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());

        (await Build().TransformAsync(principal)).Claims.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ResourceAccess_When_Transforming_Then_OnlyTheRolesOfTheApiAudienceAreAdded()
    {
        var principal = User(new Claim("resource_access", """{"healthy-api":{"roles":["secretary",""]},"account":{"roles":["manage-account"]}}"""));

        var result = await Build().TransformAsync(principal);

        result.FindAll(ClaimTypes.Role).Select(c => c.Value).ShouldBe(["secretary"]);
    }

    [Theory]
    [InlineData("realm_access", "not-json")]
    [InlineData("resource_access", "not-json")]
    [InlineData("resource_access", """{"account":{"roles":["manage-account"]}}""")]
    [InlineData("resource_access", """{"healthy-api":{}}""")]
    public async Task Given_AnUnusableRoleClaim_When_Transforming_Then_NoRoleIsGranted(string claim, string value)
    {
        var result = await Build().TransformAsync(User(new Claim(claim, value)));

        result.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }
}
