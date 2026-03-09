using System.Net;
using Microsoft.Extensions.Configuration;

namespace Healthy.E2E.Tests;

/// <summary>
/// Provides an HttpClient configured for the E2E Gateway base URL (from E2E:GatewayBaseUrl or E2E__GatewayBaseUrl env).
/// Optional E2E:BearerToken / E2E__BearerToken for auth tests.
/// </summary>
public sealed class GatewayE2EFixture : IDisposable
{
    public HttpClient HttpClient { get; }

    /// <summary>
    /// When set, use this token for requests that require auth (e.g. test 15). From E2E:BearerToken or E2E__BearerToken.
    /// </summary>
    public string? BearerToken { get; }

    public GatewayE2EFixture()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.E2E.json", optional: true)
            .Build();

        var baseUrl = Environment.GetEnvironmentVariable("E2E__GatewayBaseUrl")
            ?? config["E2E:GatewayBaseUrl"]
            ?? "http://localhost:5160";
        baseUrl = baseUrl.TrimEnd('/');

        BearerToken = Environment.GetEnvironmentVariable("E2E__BearerToken")
            ?? config["E2E:BearerToken"];

        var handler = new HttpClientHandler();
        if (baseUrl.StartsWith("https", StringComparison.OrdinalIgnoreCase))
            handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;

        HttpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(baseUrl),
            Timeout = TimeSpan.FromSeconds(10)
        };
        HttpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
    }

    public void Dispose() => HttpClient.Dispose();
}
