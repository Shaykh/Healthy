using Healthy.Shared.Application.Resilience;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Resilience;

/// <summary>
/// Enregistre le pipeline de nouvelle tentative applicatif (Polly) et ses options.
/// À appeler depuis la couche Infrastructure d'un service ; les décorateurs CQRS de la couche Application
/// (<c>AddCqrsHandlers</c>) l'utilisent pour les commandes.
/// </summary>
public static class ApplicationRetryServiceCollectionExtensions
{
    /// <summary>
    /// Adds the application retry pipeline (Polly) for critical operations.
    /// Binds options from configuration section "ApplicationRetry" if present.
    /// </summary>
    public static IServiceCollection AddApplicationRetryPipeline(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ApplicationRetryOptions>(configuration.GetSection(ApplicationRetryOptions.SectionName));
        services.AddSingleton<IApplicationRetryPipeline, ApplicationRetryPipeline>();
        return services;
    }
}
