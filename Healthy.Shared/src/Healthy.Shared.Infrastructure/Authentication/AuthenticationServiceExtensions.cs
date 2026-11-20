using Healthy.Shared.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
    /// Adds JWT Bearer authentication using the "Authentication" configuration section.
    /// Expects: Authority (e.g. https://keycloak-host/realms/healthy), optional Audience (e.g. client id).
    /// When Authority is missing or empty, authentication is not added (e.g. for local dev without Keycloak).
    /// </summary>
    public static IServiceCollection AddKeycloakJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(ConfigurationSectionName);
        var authority = section["Authority"];
        var audience = section["Audience"];

        if (string.IsNullOrWhiteSpace(authority))
        {
            // Apps still call UseAuthentication/UseAuthorization; register core services when JWT is disabled.
            services.AddAuthentication();
            // Les politiques nommées doivent exister (les contrôleurs les référencent) ; sans Keycloak elles sont permissives.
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
