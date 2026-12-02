using Yarp.ReverseProxy.Forwarder;

namespace Healthy.Gateway.Resilience;

/// <summary>
/// Enregistre le circuit breaker des requêtes de la Gateway vers les services en aval et remplace la fabrique de clients HTTP par défaut du forwarder.
/// </summary>
public static class CircuitBreakerServiceCollectionExtensions
{
    /// <summary>
    /// Ajoute le circuit breaker aux requêtes proxifiées vers les services en aval.
    /// Lie les options à la section de configuration « CircuitBreaker » (facultative).
    /// </summary>
    public static IServiceCollection AddGatewayCircuitBreaker(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CircuitBreakerOptions>(configuration.GetSection(CircuitBreakerOptions.SectionName));
        services.AddSingleton<IForwarderHttpClientFactory, CircuitBreakerForwarderHttpClientFactory>();
        return services;
    }
}
