using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Healthy.Gateway.Extensions;

/// <summary>
/// Configures health checks that probe all backend APIs from the ReverseProxy cluster configuration,
/// and optional Redis health check when Redis is configured.
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>
    /// Adds URL health checks for each backend cluster destination and optional Redis check.
    /// Reads from configuration sections "ReverseProxy:Clusters" and "Redis" (ConnectionString).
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
    /// Adds a Redis health check when Redis:ConnectionString is configured.
    /// </summary>
    private static void AddRedisHealthCheck(IHealthChecksBuilder builder, IConfiguration configuration)
    {
        var connectionString = configuration.GetSection("Redis")["ConnectionString"];
        if (string.IsNullOrWhiteSpace(connectionString))
            return;
        builder.AddRedis(connectionString.Trim(), "redis", HealthStatus.Degraded, new[] { "redis" });
    }
}
