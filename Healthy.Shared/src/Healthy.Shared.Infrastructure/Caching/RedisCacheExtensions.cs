using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Caching;

/// <summary>
/// Extensions pour configurer Redis comme cache distribué.
/// </summary>
public static class RedisCacheExtensions
{
    /// <summary>
    /// Clé de la section de configuration de Redis (<c>ConnectionString</c>, <c>InstanceName</c> facultatif).
    /// </summary>
    public const string ConfigurationSectionName = "Redis";

    /// <summary>
    /// Ajoute le cache distribué Redis, configuré par la section de configuration <c>Redis</c>.
    /// Attend <c>ConnectionString</c> ; <c>InstanceName</c> (préfixe des clés) est facultatif.
    /// Si <c>ConnectionString</c> est absente ou vide, aucun cache n'est enregistré (par exemple en développement local sans Redis).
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
