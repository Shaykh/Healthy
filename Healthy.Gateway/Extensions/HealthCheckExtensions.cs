using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Healthy.Gateway.Extensions;

/// <summary>
/// Configures health checks that probe all backend APIs from the ReverseProxy cluster configuration.
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>
    /// Adds URL health checks for each backend cluster destination.
    /// Reads from configuration section "ReverseProxy:Clusters".
    /// </summary>
    public static IHealthChecksBuilder AddBackendHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var builder = services.AddHealthChecks();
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
}
