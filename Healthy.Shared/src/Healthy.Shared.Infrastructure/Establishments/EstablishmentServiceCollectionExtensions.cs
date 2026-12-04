using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>Enregistrement du contexte d'établissement et de l'intercepteur RLS (couche Infrastructure).</summary>
public static class EstablishmentServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre le contexte d'établissement (<see cref="IEstablishmentContext"/> et <see cref="IEstablishmentContextAccessor"/>, une seule instance, isolée par
    /// flux asynchrone) et <see cref="EstablishmentRlsConnectionInterceptor"/>. Idempotent. Chaque <c>DbContext</c> ajoute l'intercepteur par
    /// <c>options.AddInterceptors(sp.GetRequiredService&lt;EstablishmentRlsConnectionInterceptor&gt;())</c>.
    /// </summary>
    public static IServiceCollection AddEstablishmentContextInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<EstablishmentContext>();
        services.TryAddSingleton<IEstablishmentContext>(sp => sp.GetRequiredService<EstablishmentContext>());
        services.TryAddSingleton<IEstablishmentContextAccessor>(sp => sp.GetRequiredService<EstablishmentContext>());
        services.TryAddSingleton<EstablishmentRlsConnectionInterceptor>();
        return services;
    }
}
