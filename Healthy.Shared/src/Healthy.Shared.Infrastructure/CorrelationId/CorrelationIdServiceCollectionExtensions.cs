using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Extension methods for correlation ID support.
/// </summary>
public static class CorrelationIdServiceCollectionExtensions
{
    /// <summary>
    /// Registers the correlation ID accessor (scoped). Call from API startup.
    /// </summary>
    public static IServiceCollection AddCorrelationId(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<CorrelationIdAccessor>();
        services.AddScoped<ICorrelationIdAccessor>(sp => sp.GetRequiredService<CorrelationIdAccessor>());
        services.AddScoped<Healthy.Shared.Application.Logging.ICorrelationIdProvider>(sp => sp.GetRequiredService<CorrelationIdAccessor>());
        return services;
    }

    /// <summary>
    /// Adds the correlation ID middleware. Ensures every request has a correlation ID and it is propagated.
    /// Register early in the pipeline (e.g. before exception handler).
    /// </summary>
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CorrelationIdMiddleware>();
    }
}
