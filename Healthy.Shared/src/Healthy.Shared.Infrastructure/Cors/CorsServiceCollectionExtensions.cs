using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Cors;

/// <summary>
/// Configurable CORS for APIs and the Gateway.
/// Reads from configuration section "Cors": AllowedOrigins (array), AllowAnyOrigin (bool).
/// In production, set AllowedOrigins to explicit origins; avoid AllowAnyOrigin.
/// </summary>
public static class CorsServiceCollectionExtensions
{
    private const string CorsSectionName = "Cors";
    private const string DefaultPolicyName = "HealthyCors";

    /// <summary>
    /// Adds CORS using configuration. When <c>Cors:AllowAnyOrigin</c> is true, allows any origin (suitable for development).
    /// When <c>Cors:AllowedOrigins</c> is set, allows only those origins.
    /// When the Cors section is present but no origins and AllowAnyOrigin is false, no origins are allowed (secure for production).
    /// When the Cors section is absent, allows any origin for backward compatibility with existing setups.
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
    /// Uses the Healthy CORS policy. Call after UseHttpsRedirection and before UseAuthentication.
    /// </summary>
    public static IApplicationBuilder UseHealthyCors(this IApplicationBuilder app)
    {
        return app.UseCors(DefaultPolicyName);
    }
}
