using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Authentication;

/// <summary>
/// Authentification de la Gateway (itération 03, tâche 4, étape 5) : démarrage en Development sans <c>Authority</c> (schéma <c>Development</c>)
/// et <c>/health</c> anonyme même quand une <c>Authority</c> est renseignée.
/// </summary>
public class GatewayAuthenticationTests
{
    private static WebApplicationFactory<Program> CreateFactory(string environment, string? authority) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("RateLimiting:Disabled", "true");
            if (authority is not null)
            {
                // URL factice : aucune métadonnée OIDC n'est chargée pour un appel anonyme sur un endpoint anonyme.
                builder.UseSetting("Authentication:Realms:Professionals:Authority", authority);
                builder.UseSetting("Authentication:RequireHttpsMetadata", "false");
            }
            else
            {
                builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            }
        });

    [Fact]
    public async Task Given_AuthorityConfigured_When_AnonymousGetHealth_Then_NotUnauthorized()
    {
        await using var factory = CreateFactory("Development", "http://keycloak.invalid/realms/healthy");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        // 200 ou 503 selon les backends (absents en test) ; jamais 401 : /health est anonyme comme sur les 7 API.
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_NoAuthorityInDevelopment_When_Starting_Then_GatewayStartsAndAnswersHealth()
    {
        await using var factory = CreateFactory("Development", authority: null);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public void Given_NoAuthorityInProduction_When_Starting_Then_Throws()
    {
        using var factory = CreateFactory("Production", authority: null);

        var exception = Should.Throw<InvalidOperationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("Authentication:Realms:Professionals:Authority");
    }
}
