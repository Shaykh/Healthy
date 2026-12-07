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
/// Pile Docker (D24) : l'<c>Authority</c> est l'URL interne de Keycloak (<c>http://keycloak:8080/realms/…</c>) alors que les jetons portent l'émetteur public
/// (<c>http://localhost:8080/realms/…</c>, celui des métadonnées). Le sélecteur compare le <b>chemin</b> de <c>iss</c> à celui de l'<c>Authority</c> ; il ne fait que router,
/// la validation (signature, émetteur des métadonnées, audience) reste celle du schéma choisi.
/// </summary>
public sealed class PublicIssuerAuthenticationTests : IDisposable
{
    private const string Audience = "healthy-api";

    private readonly TestIssuer _patients = new("http://keycloak:8080/realms/patients", "http://localhost:8080/realms/patients");
    private readonly TestIssuer _professionals = new("http://keycloak:8080/realms/professionals", "http://localhost:8080/realms/professionals");

    public void Dispose()
    {
        _patients.Dispose();
        _professionals.Dispose();
    }

    private ServiceProvider BuildProvider()
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns("Production");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Audience"] = Audience,
            [AuthenticationServiceExtensions.PatientsAuthorityKey] = _patients.Authority,
            [AuthenticationServiceExtensions.ProfessionalsAuthorityKey] = _professionals.Authority
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddKeycloakJwtAuthentication(configuration, environment.Object);
        _patients.TrustIn(services, AuthenticationServiceExtensions.PatientsScheme);
        _professionals.TrustIn(services, AuthenticationServiceExtensions.ProfessionalsScheme);
        return services.BuildServiceProvider();
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(ServiceProvider provider, string token)
    {
        using var scope = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers.Authorization = $"Bearer {token}";
        return await scope.ServiceProvider.GetRequiredService<IAuthenticationService>().AuthenticateAsync(context, scheme: null);
    }

    [Fact]
    public async Task Given_ProfessionalsTokenWithPublicIssuer_When_AuthorityIsInternal_Then_AcceptedByTheProfessionalsScheme()
    {
        using var provider = BuildProvider();
        var token = _professionals.CreateToken(Audience);

        var result = await AuthenticateAsync(provider, token);

        result.Succeeded.ShouldBeTrue(result.Failure?.ToString());
        result.Ticket!.AuthenticationScheme.ShouldBe(AuthenticationServiceExtensions.ProfessionalsScheme);
    }

    [Fact]
    public async Task Given_PatientsTokenWithPublicIssuer_When_AuthorityIsInternal_Then_AcceptedByThePatientsScheme()
    {
        using var provider = BuildProvider();

        var result = await AuthenticateAsync(provider, _patients.CreateToken(Audience));

        result.Succeeded.ShouldBeTrue(result.Failure?.ToString());
        result.Ticket!.AuthenticationScheme.ShouldBe(AuthenticationServiceExtensions.PatientsScheme);
    }

    [Fact]
    public async Task Given_TokenWithPatientsPathSignedByAnotherKey_When_Authenticating_Then_Refused()
    {
        // Le chemin ne fait que router : la signature est vérifiée par les clés du realm patients.
        using var provider = BuildProvider();
        var forged = _professionals.CreateToken(Audience, issuerOverride: _patients.Issuer);

        (await AuthenticateAsync(provider, forged)).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TokenWithKnownPathButUnexpectedIssuerString_When_Authenticating_Then_RefusedByMetadataIssuerValidation()
    {
        using var provider = BuildProvider();
        var token = _professionals.CreateToken(Audience, issuerOverride: "http://evil.test/realms/professionals");

        (await AuthenticateAsync(provider, token)).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TokenWithUnknownPath_When_Authenticating_Then_Refused()
    {
        using var provider = BuildProvider();

        (await AuthenticateAsync(provider, _professionals.CreateToken(Audience, issuerOverride: "http://localhost:8080/realms/other"))).Succeeded.ShouldBeFalse();
    }
}
