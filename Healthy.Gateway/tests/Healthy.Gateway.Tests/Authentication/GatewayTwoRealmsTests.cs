using System.Net;
using System.Security.Cryptography;
using Healthy.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Authentication;

/// <summary>
/// D7 (CT-11-010, côté Gateway) : la Gateway valide les jetons des deux realms (<c>patients</c> et <c>professionals</c>), avec l'audience commune
/// <c>healthy-api</c>, et refuse un autre émetteur ou une autre audience.
/// </summary>
public sealed class GatewayTwoRealmsTests : IDisposable
{
    private const string Audience = "healthy-api";
    private const string PatientsAuthority = "http://keycloak.test/realms/patients";
    private const string ProfessionalsAuthority = "http://keycloak.test/realms/professionals";

    private readonly RSA _patientsKey = RSA.Create(2048);
    private readonly RSA _professionalsKey = RSA.Create(2048);
    private readonly RSA _strangerKey = RSA.Create(2048);

    public void Dispose()
    {
        _patientsKey.Dispose();
        _professionalsKey.Dispose();
        _strangerKey.Dispose();
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Audience", Audience);
            builder.UseSetting(AuthenticationServiceExtensions.PatientsAuthorityKey, PatientsAuthority);
            builder.UseSetting(AuthenticationServiceExtensions.ProfessionalsAuthorityKey, ProfessionalsAuthority);
            builder.UseSetting("Authentication:RequireHttpsMetadata", "false");
            builder.ConfigureTestServices(services =>
            {
                Trust(services, AuthenticationServiceExtensions.PatientsScheme, PatientsAuthority, _patientsKey);
                Trust(services, AuthenticationServiceExtensions.ProfessionalsScheme, ProfessionalsAuthority, _professionalsKey);
            });
        });

    private static void Trust(IServiceCollection services, string scheme, string authority, RSA key)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = authority };
        configuration.SigningKeys.Add(new RsaSecurityKey(key) { KeyId = scheme });
        services.Configure<JwtBearerOptions>(
            scheme,
            options => options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration));
    }

    private static string Token(RSA key, string keyId, string issuer, string audience) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key) { KeyId = keyId }, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object> { ["sub"] = "user-1" }
        });

    private static async Task<bool> AuthenticatesAsync(WebApplicationFactory<Program> factory, string token)
    {
        using var scope = factory.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers.Authorization = $"Bearer {token}";
        var result = await scope.ServiceProvider.GetRequiredService<IAuthenticationService>().AuthenticateAsync(context, scheme: null);
        return result.Succeeded;
    }

    [Fact]
    public async Task Given_TokensOfBothRealms_When_Authenticating_Then_Accepted()
    {
        await using var factory = CreateFactory();

        (await AuthenticatesAsync(factory, Token(_patientsKey, "Patients", PatientsAuthority, Audience))).ShouldBeTrue();
        (await AuthenticatesAsync(factory, Token(_professionalsKey, "Professionals", ProfessionalsAuthority, Audience))).ShouldBeTrue();
    }

    [Fact]
    public async Task Given_UnknownIssuerOrOtherAudience_When_Authenticating_Then_Refused()
    {
        await using var factory = CreateFactory();

        (await AuthenticatesAsync(factory, Token(_strangerKey, "x", "http://other.test/realms/other", Audience))).ShouldBeFalse();
        (await AuthenticatesAsync(factory, Token(_patientsKey, "Patients", PatientsAuthority, "other-api"))).ShouldBeFalse();
        (await AuthenticatesAsync(factory, Token(_professionalsKey, "Professionals", ProfessionalsAuthority, "healthy-backoffice"))).ShouldBeFalse();
    }

    /// <summary>REV-11-002 : un jeton d'apparence JWS mais illisible donne 401 et non 500.</summary>
    [Theory]
    [InlineData("aaa.bbb.ccc")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.eyJpc3MiOjF9.c2ln")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.bm90LWpzb24.c2ln")]
    public async Task Given_UnreadableJwsLookingToken_When_CallingGateway_Then_Unauthorized(string token)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/patients/me");
        request.Headers.Authorization = new("Bearer", token);
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problem = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("code").GetString().ShouldBe("auth.unauthenticated");
    }

    [Fact]
    public async Task Given_ProfessionalsTokenSignedWithPatientsKey_When_CallingGateway_Then_Unauthorized()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var forged = Token(_patientsKey, "Patients", ProfessionalsAuthority, Audience);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/patients/me");
        request.Headers.Authorization = new("Bearer", forged);
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
