using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Méthodes d'extension pour la prise en charge de l'identifiant de corrélation.
/// </summary>
public static class CorrelationIdServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre l'accesseur de l'identifiant de corrélation (portée scoped). À appeler au démarrage de l'API.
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
    /// Ajoute le middleware d'identifiant de corrélation : il garantit que chaque requête en porte un et qu'il est propagé.
    /// À enregistrer tôt dans le pipeline (par exemple avant le gestionnaire d'exceptions).
    /// </summary>
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CorrelationIdMiddleware>();
    }
}
