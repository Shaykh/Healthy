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
/// Extensions for configuring JWT Bearer authentication (e.g. Keycloak / OIDC) across APIs and the gateway.
/// </summary>
public static class AuthenticationServiceExtensions
{
    /// <summary>
    /// Configuration section key for authentication settings (Authority, Audience).
    /// </summary>
    public const string ConfigurationSectionName = "Authentication";

    /// <summary>
    /// Ajoute l'authentification JWT Bearer d'après la section de configuration « Authentication ».
    /// Attend : <c>Authority</c> (par exemple https://keycloak-host/realms/healthy) et, en option, <c>Audience</c> (par exemple l'identifiant client).
    /// Quand <c>Authority</c> est absente ou vide, l'authentification n'est pas ajoutée (mode permissif) <b>uniquement en environnement
    /// Development</b> (développement local sans Keycloak). Ailleurs, l'absence d'<c>Authority</c> est une erreur de configuration et le
    /// démarrage échoue (REV-02-003).
    /// </summary>
    /// <param name="services">Collection de services.</param>
    /// <param name="configuration">Configuration (section <c>Authentication</c>).</param>
    /// <param name="environment">Environnement d'hébergement : le mode permissif sans <c>Authority</c> n'est autorisé qu'en Development.</param>
    /// <exception cref="InvalidOperationException"><c>Authentication:Authority</c> est absent ou vide hors Development.</exception>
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

            // Apps still call UseAuthentication/UseAuthorization; register core services when JWT is disabled.
            services.AddAuthentication();
            // Les politiques nommées doivent exister (les contrôleurs les référencent) ; en Development sans Keycloak elles sont permissives.
            services.AddAuthorizationBuilder()
                .AddPolicy(Policies.RequireAdmin, p => p.RequireAssertion(_ => true))
                .AddPolicy(Policies.RequireDoctorOrNurse, p => p.RequireAssertion(_ => true))
                .AddPolicy(Policies.RequireBillingStaff, p => p.RequireAssertion(_ => true))
                .AddPolicy(Policies.RequireReceptionistOrAbove, p => p.RequireAssertion(_ => true))
                .AddPolicy(Policies.RequireMedicalRecords, p => p.RequireAssertion(_ => true));
            return services;
        }

        var builder = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority.Trim();
                options.RequireHttpsMetadata = !string.Equals(
                    configuration["Authentication:RequireHttpsMetadata"],
                    "false",
                    StringComparison.OrdinalIgnoreCase);

                if (!string.IsNullOrWhiteSpace(audience))
                {
                    options.Audience = audience.Trim();
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateAudience = true,
                        ValidAudience = audience.Trim()
                    };
                }

                options.TokenValidationParameters ??= new TokenValidationParameters();
                options.TokenValidationParameters.ValidateIssuer = true;
                options.TokenValidationParameters.ValidateLifetime = true;
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            });

        services.AddSingleton<IClaimsTransformation, KeycloakRoleClaimsTransformation>();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())
            .AddPolicy(Policies.RequireAdmin, p => p.RequireRole(Roles.Admin))
            .AddPolicy(Policies.RequireDoctorOrNurse, p => p.RequireRole(Roles.Doctor, Roles.Nurse))
            .AddPolicy(Policies.RequireBillingStaff, p => p.RequireRole(Roles.Admin, Roles.BillingStaff))
            .AddPolicy(Policies.RequireReceptionistOrAbove, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist))
            .AddPolicy(Policies.RequireMedicalRecords, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse));

        return services;
    }
}
