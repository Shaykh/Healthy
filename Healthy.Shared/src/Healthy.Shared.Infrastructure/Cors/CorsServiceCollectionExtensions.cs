using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Cors;

/// <summary>
/// CORS configurable pour les API et la Gateway.
/// Lit la section de configuration <c>Cors</c> : <c>AllowedOrigins</c> (tableau) et <c>AllowAnyOrigin</c> (booléen).
/// En production, renseigner <c>AllowedOrigins</c> avec des origines explicites et éviter <c>AllowAnyOrigin</c>.
/// </summary>
public static class CorsServiceCollectionExtensions
{
    private const string CorsSectionName = "Cors";
    private const string DefaultPolicyName = "HealthyCors";

    /// <summary>
    /// Ajoute CORS d'après la configuration. Quand <c>Cors:AllowAnyOrigin</c> vaut <see langword="true"/>, toute origine est autorisée (adapté au développement).
    /// Quand <c>Cors:AllowedOrigins</c> est renseignée, seules ces origines sont autorisées.
    /// Quand la section <c>Cors</c> est présente sans origine et que <c>AllowAnyOrigin</c> vaut <see langword="false"/>, aucune origine n'est autorisée (sûr pour la production).
    /// Quand la section <c>Cors</c> est absente, toute origine est autorisée, par compatibilité avec les configurations existantes.
    /// </summary>
    public static IServiceCollection AddHealthyCors(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(CorsSectionName);
        var sectionExists = section.Exists();
        var allowAnyOrigin = section.GetValue<bool>("AllowAnyOrigin");
        var allowedOrigins = section.GetSection("AllowedOrigins").Get<string[]>() ?? [];

        // Normalize: trim and remove empty entries
        var origins = allowedOrigins
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o!.Trim())
            .ToArray();

        // When Cors section is not present, default to allow any (backward compatibility)
        var effectiveAllowAny = sectionExists ? allowAnyOrigin : true;

        services.AddCors(options =>
        {
            options.AddPolicy(DefaultPolicyName, policy =>
            {
                policy.AllowAnyMethod();
                policy.AllowAnyHeader();

                if (effectiveAllowAny)
                    policy.AllowAnyOrigin();
                else if (origins.Length > 0)
                    policy.WithOrigins(origins);
                else
                    policy.WithOrigins([]); // No origins when section present but none configured
            });
        });

        return services;
    }

    /// <summary>
    /// Utilise la politique CORS de Healthy. À appeler après <c>UseHttpsRedirection</c> et avant <c>UseAuthentication</c>.
    /// </summary>
    public static IApplicationBuilder UseHealthyCors(this IApplicationBuilder app)
    {
        return app.UseCors(DefaultPolicyName);
    }
}
