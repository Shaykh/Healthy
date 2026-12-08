using System.Security.Claims;
using Healthy.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authentication;

/// <summary>
/// D7 (CT-11-010) : les services valident les jetons des deux realms (deux schémas JWT Bearer derrière un sélecteur sur <c>iss</c>, audience commune),
/// refusent un autre émetteur ou une autre audience, et lisent les claims spécifiques de la plateforme.
/// </summary>
public sealed class MultiRealmAuthenticationTests : IDisposable
{
    private const string Audience = "healthy-api";
    private const string PatientsAuthority = "https://keycloak.test/realms/patients";
    private const string ProfessionalsAuthority = "https://keycloak.test/realms/professionals";

    private readonly TestIssuer _patients = new(PatientsAuthority);
    private readonly TestIssuer _professionals = new(ProfessionalsAuthority);
    private readonly TestIssuer _stranger = new("https://other.test/realms/other");

    public void Dispose()
    {
        _patients.Dispose();
        _professionals.Dispose();
        _stranger.Dispose();
    }

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(name);
        return environment.Object;
    }

    private ServiceProvider BuildProvider(string environmentName = "Production", bool patients = true, bool professionals = true)
    {
        var settings = new Dictionary<string, string?> { ["Authentication:Audience"] = Audience };
        if (patients)
            settings["Authentication:Realms:Patients:Authority"] = PatientsAuthority;
        if (professionals)
            settings["Authentication:Realms:Professionals:Authority"] = ProfessionalsAuthority;

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddKeycloakJwtAuthentication(configuration, Environment(environmentName));
        if (patients)
            _patients.TrustIn(services, AuthenticationServiceExtensions.PatientsScheme);
        if (professionals)
            _professionals.TrustIn(services, AuthenticationServiceExtensions.ProfessionalsScheme);
        return services.BuildServiceProvider();
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(ServiceProvider provider, string token)
    {
        // Un contexte de service par requête : les gestionnaires d'authentification mettent leur résultat en cache pour la durée de la requête.
        using var scope = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers.Authorization = $"Bearer {token}";
        return await scope.ServiceProvider.GetRequiredService<IAuthenticationService>().AuthenticateAsync(context, scheme: null);
    }

    [Fact]
    public async Task Given_TokenSignedByPatientsRealm_When_Authenticating_Then_Accepted()
    {
        using var provider = BuildProvider();
        var token = _patients.CreateToken(Audience, new Dictionary<string, object> { ["sub"] = "p-1", ["patient_id"] = "bbbbbbbb-0000-0000-0000-000000000001" });

        var result = await AuthenticateAsync(provider, token);

        result.Succeeded.ShouldBeTrue(result.Failure?.Message);
        result.Principal!.FindFirst("patient_id")!.Value.ShouldBe("bbbbbbbb-0000-0000-0000-000000000001");
    }

    [Fact]
    public async Task Given_TokenSignedByProfessionalsRealm_When_Authenticating_Then_Accepted()
    {
        using var provider = BuildProvider();
        var token = _professionals.CreateToken(Audience, new Dictionary<string, object> { ["sub"] = "pro-1", ["professional_id"] = "cccccccc-0000-0000-0000-000000000001" });

        var result = await AuthenticateAsync(provider, token);

        result.Succeeded.ShouldBeTrue(result.Failure?.Message);
        result.Principal!.FindFirst("professional_id")!.Value.ShouldBe("cccccccc-0000-0000-0000-000000000001");
    }

    [Fact]
    public async Task Given_TokenFromUnknownIssuer_When_Authenticating_Then_Refused()
    {
        using var provider = BuildProvider();

        var result = await AuthenticateAsync(provider, _stranger.CreateToken(Audience));

        result.Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_PatientsIssuerClaimSignedByProfessionalsKey_When_Authenticating_Then_Refused()
    {
        // L'émetteur annoncé sélectionne le schéma du realm patients, dont la clé ne vérifie pas la signature.
        using var provider = BuildProvider();
        var forged = _professionals.CreateToken(Audience, issuerOverride: PatientsAuthority);

        var result = await AuthenticateAsync(provider, forged);

        result.Succeeded.ShouldBeFalse();
    }

    [Theory]
    [InlineData("other-api")]
    [InlineData("healthy-backoffice")]
    public async Task Given_TokenWithAnotherAudience_When_Authenticating_Then_Refused(string audience)
    {
        using var provider = BuildProvider();

        (await AuthenticateAsync(provider, _patients.CreateToken(audience))).Succeeded.ShouldBeFalse();
        (await AuthenticateAsync(provider, _professionals.CreateToken(audience))).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_OnlyProfessionalsConfigured_When_PatientsTokenPresented_Then_Refused()
    {
        using var provider = BuildProvider(patients: false);

        var refused = await AuthenticateAsync(provider, _patients.CreateToken(Audience));
        refused.Succeeded.ShouldBeFalse();
        var accepted = await AuthenticateAsync(provider, _professionals.CreateToken(Audience));
        accepted.Succeeded.ShouldBeTrue(accepted.Failure?.ToString());
    }

    [Fact]
    public async Task Given_MalformedToken_When_Authenticating_Then_Refused()
    {
        using var provider = BuildProvider();

        (await AuthenticateAsync(provider, "not-a-jwt")).Succeeded.ShouldBeFalse();
    }

    /// <summary>REV-11-002 : un jeton d'apparence JWS (trois segments) mais dont l'en-tête, la charge utile ou <c>iss</c> est illisible ne fait pas lever d'exception au sélecteur.</summary>
    [Theory]
    [InlineData("aaa.bbb.ccc")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.bm90LWpzb24.c2ln")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.eyJpc3MiOjF9.c2ln")]
    public async Task Given_TokenWithUnreadablePayloadOrNonStringIssuer_When_Authenticating_Then_RefusedWithoutException(string token)
    {
        using var provider = BuildProvider();

        var result = await AuthenticateAsync(provider, token);

        result.Succeeded.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public void Given_NoIssuerOutsideDevelopment_When_Registering_Then_Throws(string environmentName)
    {
        var exception = Should.Throw<InvalidOperationException>(() => BuildProvider(environmentName, patients: false, professionals: false));

        exception.Message.ShouldContain("Authentication:Realms:Patients:Authority");
        exception.Message.ShouldContain("Authentication:Realms:Professionals:Authority");
    }

    [Fact]
    public async Task Given_NoIssuerInDevelopment_When_Registering_Then_DevelopmentSchemeApplies()
    {
        using var provider = BuildProvider("Development", patients: false, professionals: false);

        var scheme = await provider.GetRequiredService<IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync();

        scheme!.Name.ShouldBe(DevelopmentAuthenticationHandler.SchemeName);
    }

    [Fact]
    public void Given_OneIssuerWithoutAudience_When_Registering_Then_Throws()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:Realms:Patients:Authority"] = PatientsAuthority })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();

        var exception = Should.Throw<InvalidOperationException>(
            () => services.AddKeycloakJwtAuthentication(configuration, Environment("Production")));

        exception.Message.ShouldContain("Authentication:Audience is required");
    }

    [Fact]
    public async Task Given_TokenWithPlatformRoles_When_Authenticating_Then_OnlyKnownPlatformRolesAreRetained()
    {
        // D5 : le claim platform_roles porte tous les rôles du realm ; seuls platform_admin, verifier, support et moderator sont retenus.
        using var provider = BuildProvider();
        var token = _professionals.CreateToken(Audience, new Dictionary<string, object>
        {
            ["sub"] = "pro-1",
            ["platform_roles"] = new[] { "professional", "platform_admin", "mfa_required", "doctor", "verifier", "offline_access", "support", "moderator" }
        });

        var result = await AuthenticateAsync(provider, token);

        result.Succeeded.ShouldBeTrue(result.Failure?.Message);
        result.Principal!.FindAll("platform_roles").Select(c => c.Value)
            .ShouldBe(["platform_admin", "verifier", "support", "moderator"], ignoreOrder: true);
        result.Principal.IsInRole("platform_admin").ShouldBeTrue();
        result.Principal.IsInRole("mfa_required").ShouldBeFalse("a realm role absent from realm_access and not a platform role must not become a role claim");
    }

    [Fact]
    public async Task Given_TokenWithEstablishmentsClaim_When_Authenticating_Then_ClaimIsReadableByEstablishmentHelpers()
    {
        using var provider = BuildProvider();
        var establishmentId = Guid.NewGuid();
        var token = _professionals.CreateToken(Audience, new Dictionary<string, object>
        {
            ["establishments"] = new[] { new Dictionary<string, object> { ["id"] = establishmentId.ToString(), ["roles"] = new[] { "practitioner" } } }
        });

        var result = await AuthenticateAsync(provider, token);

        result.Succeeded.ShouldBeTrue(result.Failure?.Message);
        Healthy.Shared.Infrastructure.Establishments.EstablishmentClaims.IsMember(result.Principal!, establishmentId).ShouldBeTrue();
        Healthy.Shared.Infrastructure.Establishments.EstablishmentClaims.GetRoles(result.Principal!, establishmentId).ShouldBe(["practitioner"]);
    }
}
