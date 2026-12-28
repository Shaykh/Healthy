using System.Net;
using System.Text.Json;
using Healthy.Shared.Infrastructure.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Shared.Web.Tests.RateLimiting;

/// <summary>Limitation de débit partagée, jouée sur un hôte réel.</summary>
public sealed class ApiRateLimitingTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(params (string Key, string Value)[] settings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value));
        builder.Services.AddApiRateLimiting(builder.Configuration);
        var app = builder.Build();
        app.UseRateLimiter();
        app.MapGet("/limited", () => "ok").RequireRateLimiting(RateLimitingServiceCollectionExtensions.DefaultPolicyName);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    [Fact]
    public async Task Given_TheLimitReached_When_CallingAgain_Then_429WithRetryAfter()
    {
        var (app, client) = await StartAsync(("RateLimiting:Default:PermitLimit", "2"), ("RateLimiting:Default:WindowSeconds", "30"));
        await using var _ = app;
        using var __ = client;

        (await client.GetAsync("/limited")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/limited")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var rejected = await client.GetAsync("/limited");

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var retryAfter = int.Parse(rejected.Headers.GetValues("Retry-After").Single());
        retryAfter.ShouldBeInRange(1, 30);
        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("retryAfterSeconds").GetInt32().ShouldBe(retryAfter);
    }

    [Theory]
    [InlineData("RateLimiting:Disabled", "true")]
    [InlineData("RateLimiting:Default:PermitLimit", "0")]
    public async Task Given_LimitingSwitchedOff_When_CallingRepeatedly_Then_NothingIsRejected(string key, string value)
    {
        var settings = key == "RateLimiting:Disabled" ? [(key, value), ("RateLimiting:Default:PermitLimit", "1")] : new[] { (key, value) };
        var (app, client) = await StartAsync(settings);
        await using var _ = app;
        using var __ = client;

        for (var i = 0; i < 3; i++)
            (await client.GetAsync("/limited")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
