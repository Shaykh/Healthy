using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Healthy.Shared.Infrastructure.Authentication;

/// <summary>
/// Extensions de configuration de l'authentification JWT Bearer (par exemple Keycloak / OIDC) pour les API et la Gateway.
/// </summary>
public static class AuthenticationServiceExtensions
{
    /// <summary>
    /// Clé de la section de configuration des paramètres d'authentification (Authority, Audience).
    /// </summary>
    public const string ConfigurationSectionName = "Authentication";

    /// <summary>
    /// Ajoute l'authentification JWT Bearer d'après la section de configuration « Authentication ».
    /// Attend : <c>Authority</c> (par exemple https://keycloak-host/realms/healthy) et <c>Audience</c> (par exemple <c>healthy-api</c>), obligatoire dès qu'<c>Authority</c> est renseignée.
    /// Quand <c>Authority</c> est absente ou vide, le schéma <see cref="DevelopmentAuthenticationHandler"/> (identité configurable, D2) est utilisé
    /// <b>uniquement en environnement Development</b> (développement local sans Keycloak). Ailleurs, l'absence d'<c>Authority</c> est une erreur de configuration et le
    /// démarrage échoue (REV-02-003).
    /// </summary>
    /// <param name="services">Collection de services.</param>
    /// <param name="configuration">Configuration (section <c>Authentication</c>).</param>
    /// <param name="environment">Environnement d'hébergement : sans <c>Authority</c>, le schéma de développement (D2) n'est enregistré qu'en Development ; ailleurs le démarrage échoue (D3).</param>
    /// <exception cref="InvalidOperationException"><c>Authentication:Authority</c> est absent ou vide hors Development, ou <c>Authentication:Audience</c> est absent ou vide alors qu'<c>Authority</c> est renseignée (AN-07-09).</exception>
    public static IServiceCollection AddKeycloakJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var section = configuration.GetSection(ConfigurationSectionName);
        var authority = section["Authority"];
        var audience = section["Audience"];

        if (string.IsNullOrWhiteSpace(authority))
        {
            // Garde d'environnement (REV-02-003) : sans cette garde, un déploiement qui oublie l'Authority exposerait tous les points d'accès.
            if (!environment.IsDevelopment())
                throw new InvalidOperationException(
                    $"Authentication:Authority is required outside Development (current environment: '{environment.EnvironmentName}'). Set it to the OIDC authority URL (e.g. https://auth.example.com/realms/healthy).");

            // Schéma de développement (D2) : une identité authentifiée dont les rôles viennent de la configuration.
            // Les mêmes politiques réelles que Keycloak s'appliquent (D1).
            services.AddAuthentication(DevelopmentAuthenticationHandler.SchemeName)
                .AddScheme<DevelopmentAuthenticationOptions, DevelopmentAuthenticationHandler>(
                    DevelopmentAuthenticationHandler.SchemeName,
                    options =>
                    {
                        options.Roles = DevelopmentAuthenticationHandler.ParseRoles(
                            configuration[DevelopmentAuthenticationHandler.RolesConfigurationKey]);
                        options.Establishments = DevelopmentAuthenticationHandler.ParseEstablishments(
                            configuration[DevelopmentAuthenticationHandler.EstablishmentsConfigurationKey]);
                    });
            services.AddHealthyAuthorizationPolicies();
            return services;
        }

        // AN-07-09 : sans audience, le jeton d'un autre client du même realm serait accepté ; l'audience est donc obligatoire avec une Authority.
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException(
                "Authentication:Audience is required when Authentication:Authority is set. Set it to the expected token audience (e.g. healthy-api).");

        var builder = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority.Trim();
                options.RequireHttpsMetadata = !string.Equals(
                    configuration["Authentication:RequireHttpsMetadata"],
                    "false",
                    StringComparison.OrdinalIgnoreCase);

                options.Audience = audience.Trim();
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateAudience = true,
                    ValidAudience = audience.Trim()
                };
                options.TokenValidationParameters.ValidateIssuer = true;
                options.TokenValidationParameters.ValidateLifetime = true;
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            });

        services.AddSingleton<IClaimsTransformation, KeycloakRoleClaimsTransformation>();

        services.AddHealthyAuthorizationPolicies();

        return services;
    }

    /// <summary>
    /// Enregistre la politique de repli (<c>RequireAuthenticatedUser</c>) et les six politiques réelles du catalogue de
    /// <c>docs/SECURITE.md</c> (POL-001 à POL-006). Appelée dans tous les modes d'authentification (D1) : une seule définition des règles RBAC.
    /// </summary>
    /// <param name="services">Collection de services.</param>
    public static IServiceCollection AddHealthyAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())
            .AddPolicy(Policies.RequireAdmin, p => p.RequireRole(Roles.Admin))
            .AddPolicy(Policies.RequireDoctorOrNurse, p => p.RequireRole(Roles.Doctor, Roles.Nurse))
            .AddPolicy(Policies.RequireBillingStaff, p => p.RequireRole(Roles.Admin, Roles.BillingStaff))
            .AddPolicy(Policies.RequireReceptionistOrAbove, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist))
            .AddPolicy(Policies.RequireMedicalRecords, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse))
            .AddPolicy(Policies.RequireStaffMember, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist, Roles.BillingStaff));

        return services;
    }
}
