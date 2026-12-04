using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Web.Establishments;

/// <summary>Enregistrement et activation du contexte d'établissement dans une API.</summary>
public static class EstablishmentContextExtensions
{
    /// <summary>Enregistre le contexte d'établissement (<c>IEstablishmentContext</c>, <c>IEstablishmentContextAccessor</c>) et l'intercepteur RLS. Idempotent.</summary>
    public static IServiceCollection AddEstablishmentContext(this IServiceCollection services) =>
        services.AddEstablishmentContextInfrastructure();

    /// <summary>Ajoute <see cref="EstablishmentContextMiddleware"/> au pipeline, à placer après l'authentification.</summary>
    public static IApplicationBuilder UseEstablishmentContext(this IApplicationBuilder app) =>
        app.UseMiddleware<EstablishmentContextMiddleware>();
}
