using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Healthy.Gateway.Extensions;

/// <summary>
/// Configure les health checks qui sondent toutes les API en aval à partir de la configuration des clusters ReverseProxy,
/// ainsi qu'un health check Redis facultatif lorsque Redis est configuré.
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>
    /// Ajoute un health check d'URL pour la destination de chaque cluster, ainsi qu'un health check Redis facultatif.
    /// Lit les sections de configuration « ReverseProxy:Clusters » et « Redis » (clé ConnectionString) ; un cluster sans adresse ou dont l'URL est invalide est ignoré.
    /// </summary>
    public static IHealthChecksBuilder AddBackendHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var builder = services.AddHealthChecks();
        AddRedisHealthCheck(builder, configuration);
        var clustersSection = configuration.GetSection("ReverseProxy:Clusters");

        foreach (var cluster in clustersSection.GetChildren())
        {
            var clusterId = cluster.Key;
            var address = cluster["Destinations:default:Address"];
            if (string.IsNullOrWhiteSpace(address))
                continue;

            var healthUrl = address.TrimEnd('/') + "/health";
            try
            {
                builder.AddUrlGroup(new Uri(healthUrl), clusterId, HealthStatus.Degraded, new[] { "backends" });
            }
            catch
            {
                // Skip invalid URLs (e.g. placeholder)
            }
        }

        return builder;
    }

    /// <summary>
    /// Ajoute un health check Redis lorsque <c>Redis:ConnectionString</c> est renseignée.
    /// </summary>
    private static void AddRedisHealthCheck(IHealthChecksBuilder builder, IConfiguration configuration)
    {
        var connectionString = configuration.GetSection("Redis")["ConnectionString"];
        if (string.IsNullOrWhiteSpace(connectionString))
            return;
        builder.AddRedis(connectionString.Trim(), "redis", HealthStatus.Degraded, new[] { "redis" });
    }

    /// <summary>
    /// Mappe les endpoints de santé anonymes de la Gateway : <c>/health/live</c> (liveness, aucune sonde de dépendance, 200 tant que
    /// le processus répond), <c>/health</c> (santé agrégée : 200 uniquement si toutes les sondes sont saines, sinon 503) et
    /// <c>/health/ready</c>, alias de <c>/health</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapGatewayHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var aggregated = new HealthCheckOptions { ResponseWriter = WriteAggregatedResponseAsync };
        endpoints.MapHealthChecks("/health", aggregated).AllowAnonymous();
        endpoints.MapHealthChecks("/health/ready", aggregated).AllowAnonymous();
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            // Aucune sonde n'est exécutée : le rapport est vide donc « Healthy ».
            Predicate = _ => false
        }).AllowAnonymous();
        return endpoints;
    }

    private static async Task WriteAggregatedResponseAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = report.Status == HealthStatus.Healthy ? 200 : 503;
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalDuration = report.TotalDuration.TotalMilliseconds,
            entries = report.Entries.ToDictionary(e => e.Key, e => new
            {
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.TotalMilliseconds
            })
        });
    }
}
