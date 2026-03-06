using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace Healthy.Shared.HealthChecks;

/// <summary>
/// Shared extension methods for configuring API health checks (PostgreSQL and optional RabbitMQ).
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>
    /// Adds health check services: PostgreSQL (required) and RabbitMQ when ConnectionStrings:RabbitMQ is set.
    /// </summary>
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
            services.TryAddSingleton<IConnection>(_ =>
            {
                var factory = new ConnectionFactory
                {
                    Uri = new Uri(uri),
                    RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
                };
                return factory.CreateConnectionAsync().GetAwaiter().GetResult();
            });
            builder.AddRabbitMQ(name: "rabbitmq", failureStatus: HealthStatus.Degraded, tags: new[] { "rabbitmq" });
        }

        return services;
    }
}
