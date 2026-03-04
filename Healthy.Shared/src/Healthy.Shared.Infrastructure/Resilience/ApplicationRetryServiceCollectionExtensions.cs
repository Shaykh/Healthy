using Healthy.Shared.Application.Resilience;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Resilience;

/// <summary>
/// Registers application-level retry pipeline and options.
/// Call from a service's Infrastructure layer; then add ApplicationRetryBehavior in the Application layer's MediatR config.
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
