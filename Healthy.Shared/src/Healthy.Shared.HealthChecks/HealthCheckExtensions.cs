using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Healthy.Shared.HealthChecks;

/// <summary>
/// Shared extension methods for configuring API health checks (PostgreSQL and optional RabbitMQ).
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>Délai de la sonde RabbitMQ (création de la connexion comprise).</summary>
    internal static readonly TimeSpan RabbitMqProbeTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Adds health check services: PostgreSQL (required) and RabbitMQ when ConnectionStrings:RabbitMQ is set.
    /// </summary>
    /// <remarks>
    /// La connexion RabbitMQ de la sonde n'est plus créée de façon synchrone au démarrage : elle est ouverte paresseusement et
    /// de façon asynchrone par la sonde elle-même (<see cref="RabbitMqHealthConnectionProvider"/>), avec un délai de 5 s.
    /// Un courtier arrêté donne donc <see cref="HealthStatus.Degraded"/> sans empêcher le démarrage de l'API.
    /// </remarks>
    public static IServiceCollection AddApiHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var defaultConnection = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection string is not configured");

        var builder = services.AddHealthChecks()
            .AddNpgSql(defaultConnection);

        var rabbitConnection = configuration.GetConnectionString("RabbitMQ");
        if (!string.IsNullOrWhiteSpace(rabbitConnection))
        {
            var uri = rabbitConnection.Trim();
            services.TryAddSingleton(_ => new RabbitMqHealthConnectionProvider(new Uri(uri), RabbitMqProbeTimeout));
            builder.AddRabbitMQ(
                factory: sp => sp.GetRequiredService<RabbitMqHealthConnectionProvider>().GetConnectionAsync(),
                name: "rabbitmq",
                failureStatus: HealthStatus.Degraded,
                tags: new[] { "rabbitmq" },
                timeout: RabbitMqProbeTimeout);
        }

        return services;
    }
}
