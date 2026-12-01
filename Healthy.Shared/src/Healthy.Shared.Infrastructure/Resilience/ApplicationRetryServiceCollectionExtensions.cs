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
    /// Ajoute le pipeline de nouvelle tentative applicative (Polly) pour les opérations critiques.
    /// Lie les options à la section de configuration <c>ApplicationRetry</c> si elle est présente.
    /// </summary>
    public static IServiceCollection AddApplicationRetryPipeline(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ApplicationRetryOptions>(configuration.GetSection(ApplicationRetryOptions.SectionName));
        services.AddSingleton<IApplicationRetryPipeline, ApplicationRetryPipeline>();
        return services;
    }
}
