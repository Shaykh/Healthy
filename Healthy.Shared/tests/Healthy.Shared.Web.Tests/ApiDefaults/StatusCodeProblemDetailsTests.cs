using System.Net;
using System.Text.Json;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Web.Tests.ApiDefaults;

/// <summary>
/// Task 8 (D14, CT-09-007) : les réponses d'erreur sans corps des services (401, 403, 404 de routage, 405) suivent le format problem+json C11 ;
/// une réponse qui a déjà un corps n'est jamais réécrite.
/// </summary>
public sealed class StatusCodeProblemDetailsTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(bool fakeAuthority)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowAnyOrigin"] = "true",
            ["Authentication:Realms:Professionals:Authority"] = fakeAuthority ? "http://keycloak.invalid/realms/healthy" : string.Empty,
            ["Authentication:Audience"] = "healthy-api",
            ["Authentication:RequireHttpsMetadata"] = "false",
            ["RateLimiting:Disabled"] = "true"
        });
        builder.AddSharedApiDefaults("Test API");
        builder.Services.AddHealthChecks();
        var app = builder.Build();
        app.UseSharedApiDefaults();
        app.MapGet("/secure", () => "ok").RequireAuthorization();
        app.MapGet("/forbidden", () => "ok").RequireAuthorization(policy => policy.RequireRole("nobody"));
        app.MapGet("/get-only", () => "ok").AllowAnonymous();
        app.MapGet("/with-body", (HttpContext context) =>
            Results.Json(new { title = "custom" }, statusCode: StatusCodes.Status404NotFound)).AllowAnonymous();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Given_AnonymousCallOnProtectedRoute_When_Requested_Then_401AuthUnauthenticated()
    {
        var (app, client) = await StartAsync(fakeAuthority: true);
        await using var _ = app;
        using var __ = client;

        var problem = await ReadProblemAsync(await client.GetAsync("/secure"), HttpStatusCode.Unauthorized);

        problem.GetProperty("code").GetString().ShouldBe("auth.unauthenticated");
        problem.GetProperty("category").GetString().ShouldBe("Unauthenticated");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/auth.unauthenticated");
        problem.GetProperty("status").GetInt32().ShouldBe(401);
    }

    [Fact]
    public async Task Given_AuthenticatedUserWithoutRole_When_Requested_Then_403AuthForbidden()
    {
        var (app, client) = await StartAsync(fakeAuthority: false);
        await using var _ = app;
        using var __ = client;

        var problem = await ReadProblemAsync(await client.GetAsync("/forbidden"), HttpStatusCode.Forbidden);

        problem.GetProperty("code").GetString().ShouldBe("auth.forbidden");
        problem.GetProperty("category").GetString().ShouldBe("Forbidden");
    }

    [Fact]
    public async Task Given_UnknownRoute_When_Requested_Then_404RouteNotFoundWithCorrelationId()
    {
        var (app, client) = await StartAsync(fakeAuthority: false);
        await using var _ = app;
        using var __ = client;
        using var request = new HttpRequestMessage(HttpMethod.Get, "/nope");
        request.Headers.Add(CorrelationIdConstants.HeaderName, "corr-123");

        var problem = await ReadProblemAsync(await client.SendAsync(request), HttpStatusCode.NotFound);

        problem.GetProperty("code").GetString().ShouldBe("common.route_not_found");
        problem.GetProperty("category").GetString().ShouldBe("NotFound");
        problem.GetProperty("correlationId").GetString().ShouldBe("corr-123");
    }

    [Fact]
    public async Task Given_WrongMethodOnExistingRoute_When_Requested_Then_405MethodNotAllowed()
    {
        var (app, client) = await StartAsync(fakeAuthority: false);
        await using var _ = app;
        using var __ = client;

        var response = await client.PostAsync("/get-only", content: null);

        var problem = await ReadProblemAsync(response, HttpStatusCode.MethodNotAllowed);
        problem.GetProperty("code").GetString().ShouldBe("common.method_not_allowed");
        problem.GetProperty("category").GetString().ShouldBe("InvalidOperation");
        response.Content.Headers.Allow.ShouldContain("GET");
    }

    [Fact]
    public async Task Given_ResponseWithItsOwnBody_When_Requested_Then_BodyIsNeverRewritten()
    {
        var (app, client) = await StartAsync(fakeAuthority: false);
        await using var _ = app;
        using var __ = client;

        var response = await client.GetAsync("/with-body");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        (await response.Content.ReadAsStringAsync()).ShouldContain("custom");
    }

    [Theory]
    [InlineData(418, false)]
    [InlineData(429, false)]
    [InlineData(502, false)]
    [InlineData(504, false)]
    [InlineData(500, true)]
    public void Given_StatusWithoutMapping_When_TryCreate_Then_ReturnsFalse(int status, bool gateway)
    {
        StatusCodeProblems.TryCreate(status, correlationId: null, gateway, out var problem).ShouldBeFalse();

        problem.ShouldBeNull();
    }

    [Theory]
    [InlineData(502, "gateway.upstream_unavailable", "Internal")]
    [InlineData(504, "gateway.upstream_timeout", "Internal")]
    public void Given_GatewayProxyStatus_When_TryCreate_Then_ReturnsGatewayProblem(int status, string code, string category)
    {
        StatusCodeProblems.TryCreate(status, "corr", gateway: true, out var problem).ShouldBeTrue();

        problem!.Extensions["code"].ShouldBe(code);
        problem.Extensions["category"].ShouldBe(category);
        problem.Extensions["correlationId"].ShouldBe("corr");
        problem.Status.ShouldBe(status);
    }
}
