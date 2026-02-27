using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Caching;

/// <summary>
/// Extensions for configuring Redis as the distributed cache backend.
/// </summary>
public static class RedisCacheExtensions
{
    /// <summary>
    /// Configuration section key for Redis (ConnectionString, optional InstanceName).
    /// </summary>
    public const string ConfigurationSectionName = "Redis";

    /// <summary>
    /// Adds Redis distributed cache. Reads from configuration section "Redis".
    /// Expects: ConnectionString. Optional: InstanceName (key prefix).
    /// When ConnectionString is missing or empty, no cache is registered (e.g. for local dev without Redis).
    /// </summary>
    public static IServiceCollection AddRedisDistributedCache(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(ConfigurationSectionName);
        var connectionString = section["ConnectionString"];

        if (string.IsNullOrWhiteSpace(connectionString))
            return services;

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = connectionString.Trim();
            var instanceName = section["InstanceName"];
            if (!string.IsNullOrWhiteSpace(instanceName))
                options.InstanceName = instanceName.Trim();
        });

        return services;
    }
}
