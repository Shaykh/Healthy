using Microsoft.OpenApi;

namespace Healthy.Gateway.Extensions;

/// <summary>
/// Configure l'interface Swagger agrégée de la Gateway, avec un document par API en aval.
/// Les spécifications OpenAPI des services sont récupérées à l'adresse /swagger/v1/swagger.json de chacun.
/// </summary>
public static class SwaggerExtensions
{
    private const string SwaggerDocPath = "/swagger/v1/swagger.json";

    /// <summary>
    /// Ajoute Swagger avec un document pour la Gateway elle-même et enregistre le client HTTP qui sert à récupérer
    /// la spécification OpenAPI de chaque service en aval ; celle-ci est exposée à l'adresse /swagger/docs/{clusterId}.json.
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
    /// Mappe l'endpoint qui récupère la spécification OpenAPI d'un service en aval (/swagger/docs/{clusterId}.json) ;
    /// il répond 404 pour un cluster inconnu et 503 si le service est injoignable.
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
    /// Configure l'interface Swagger pour proposer une liste déroulante de toutes les API en aval.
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
