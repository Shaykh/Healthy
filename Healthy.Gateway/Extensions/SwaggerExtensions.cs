using Microsoft.OpenApi.Models;
using Microsoft.AspNetCore.Hosting;

namespace Healthy.Gateway.Extensions;

/// <summary>
/// Configures aggregated Swagger UI at the gateway with one document per backend API.
/// Backend OpenAPI specs are fetched from each service's /swagger/v1/swagger.json.
/// </summary>
public static class SwaggerExtensions
{
    private const string SwaggerDocPath = "/swagger/v1/swagger.json";

    /// <summary>
    /// Adds Swagger UI with multiple documents (one per backend). Registers an endpoint
    /// that proxies each backend's OpenAPI spec at /swagger/docs/{clusterId}.json.
    /// </summary>
    public static IServiceCollection AddGatewaySwagger(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        services.AddHttpClient("SwaggerProxy", client => { })
            .ConfigurePrimaryHttpMessageHandler(() =>
            {
                var handler = new HttpClientHandler();
                if (environment.IsDevelopment())
                    handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
                return handler;
            });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("gateway", new OpenApiInfo
            {
                Title = "Healthy API Gateway",
                Version = "1.0",
                Description = "Single entry point to all Healthy microservices. Select a service from the dropdown to view its API."
            });
        });

        return services;
    }

    /// <summary>
    /// Maps the endpoint that fetches a backend's OpenAPI spec and Swagger UI.
    /// Call after UseSwagger and UseSwaggerUI, or integrate into the pipeline.
    /// </summary>
    public static void MapGatewaySwaggerEndpoints(this WebApplication app)
    {
        var configuration = app.Configuration;
        var clustersSection = configuration.GetSection("ReverseProxy:Clusters");

        // Build a map of cluster id -> base address for the proxy endpoint
        var clusterAddresses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cluster in clustersSection.GetChildren())
        {
            var address = cluster["Destinations:default:Address"];
            if (!string.IsNullOrWhiteSpace(address))
                clusterAddresses[cluster.Key] = address.TrimEnd('/');
        }

        // Endpoint that returns a backend's OpenAPI spec (gateway proxies the request)
        app.MapGet("/swagger/docs/{clusterId}.json", async (string clusterId, IHttpClientFactory factory) =>
        {
            if (!clusterAddresses.TryGetValue(clusterId, out var baseAddress))
                return Results.NotFound();

            var url = baseAddress + SwaggerDocPath;
            try
            {
                var client = factory.CreateClient("SwaggerProxy");
                var json = await client.GetStringAsync(url);
                return Results.Content(json, "application/json");
            }
            catch (Exception ex)
            {
                return Results.Json(new { error = "Backend unreachable", detail = ex.Message }, statusCode: 503);
            }
        })
        .ExcludeFromDescription()
        .WithName("GetBackendSwagger");

        // Swagger UI is configured in UseSwaggerUI below with multiple endpoints
    }

    /// <summary>
    /// Configures Swagger UI to show a dropdown of all backend APIs.
    /// </summary>
    public static void UseGatewaySwaggerUI(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/gateway.json", "Gateway (overview)");

            var configuration = app.Configuration;
            var clustersSection = configuration.GetSection("ReverseProxy:Clusters");
            foreach (var cluster in clustersSection.GetChildren())
            {
                var clusterId = cluster.Key;
                var address = cluster["Destinations:default:Address"];
                if (string.IsNullOrWhiteSpace(address))
                    continue;

                var title = ClusterIdToTitle(clusterId);
                options.SwaggerEndpoint($"/swagger/docs/{clusterId}.json", title);
            }
        });
    }

    private static string ClusterIdToTitle(string clusterId)
    {
        // patient-api -> Patient API, medicalrecords-api -> Medical Records API
        if (clusterId.EndsWith("-api", StringComparison.OrdinalIgnoreCase))
            clusterId = clusterId[..^4];
        return string.Join(' ', clusterId.Split('-').Select(s =>
            s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant() : s));
    }
}
