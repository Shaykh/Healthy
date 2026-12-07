using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests;

/// <summary>Task 8 (D14, CT-09-007) : les erreurs sans corps de la Gateway (401, 404, 502, 504) suivent le format problem+json C11.</summary>
public sealed class StatusCodeProblemDetailsTests
{
    private static WebApplicationFactory<Program> CreateFactory(string? authority, string? upstreamAddress = null, string? activityTimeout = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", authority ?? string.Empty);
            if (authority is not null)
                builder.UseSetting("Authentication:RequireHttpsMetadata", "false");
            if (upstreamAddress is not null)
                builder.UseSetting("ReverseProxy:Clusters:patient-api:Destinations:default:Address", upstreamAddress);
            if (activityTimeout is not null)
                builder.UseSetting("ReverseProxy:Clusters:patient-api:HttpRequest:ActivityTimeout", activityTimeout);
        });

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Given_AnonymousCallOnProxiedRoute_When_Requested_Then_401AuthUnauthenticated()
    {
        await using var factory = CreateFactory("http://keycloak.invalid/realms/healthy");
        using var client = factory.CreateClient();

        var problem = await ReadProblemAsync(await client.GetAsync("/api/v1/Patients"), HttpStatusCode.Unauthorized);

        problem.GetProperty("code").GetString().ShouldBe("auth.unauthenticated");
        problem.GetProperty("category").GetString().ShouldBe("Unauthenticated");
        problem.GetProperty("type").GetString().ShouldBe("https://healthy.ci/problems/auth.unauthenticated");
    }

    [Fact]
    public async Task Given_UnknownRoute_When_Requested_Then_404RouteNotFound()
    {
        await using var factory = CreateFactory(authority: null);
        using var client = factory.CreateClient();

        var problem = await ReadProblemAsync(await client.GetAsync("/api/v1/does-not-exist"), HttpStatusCode.NotFound);

        problem.GetProperty("code").GetString().ShouldBe("common.route_not_found");
        problem.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Given_UnreachableUpstream_When_Requested_Then_502UpstreamUnavailable()
    {
        await using var factory = CreateFactory(authority: null, upstreamAddress: "http://127.0.0.1:1");
        using var client = factory.CreateClient();

        var problem = await ReadProblemAsync(await client.GetAsync("/api/v1/Patients"), HttpStatusCode.BadGateway);

        problem.GetProperty("code").GetString().ShouldBe("gateway.upstream_unavailable");
        problem.GetProperty("category").GetString().ShouldBe("Internal");
    }

    [Fact]
    public async Task Given_UpstreamThatDoesNotAnswerInTime_When_Requested_Then_504UpstreamTimeout()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var upstream = builder.Build();
        upstream.Map("/{**path}", async (CancellationToken ct) => await Task.Delay(TimeSpan.FromSeconds(30), ct));
        await upstream.StartAsync();
        var address = upstream.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        await using var factory = CreateFactory(authority: null, upstreamAddress: address, activityTimeout: "00:00:01");
        using var client = factory.CreateClient();

        var problem = await ReadProblemAsync(await client.GetAsync("/api/v1/Patients"), HttpStatusCode.GatewayTimeout);

        problem.GetProperty("code").GetString().ShouldBe("gateway.upstream_timeout");
    }

    [Fact]
    public async Task Given_ProblemJsonFromAService_When_ProxiedByTheGateway_Then_BodyIsNotRewritten()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var upstream = builder.Build();
        upstream.Map("/{**path}", (HttpContext context) =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "application/problem+json";
            return context.Response.WriteAsync("{\"code\":\"patient.not_found\"}");
        });
        await upstream.StartAsync();
        var address = upstream.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        await using var factory = CreateFactory(authority: null, upstreamAddress: address);
        using var client = factory.CreateClient();

        var problem = await ReadProblemAsync(await client.GetAsync("/api/v1/Patients/1"), HttpStatusCode.NotFound);

        problem.GetProperty("code").GetString().ShouldBe("patient.not_found");
    }
}
