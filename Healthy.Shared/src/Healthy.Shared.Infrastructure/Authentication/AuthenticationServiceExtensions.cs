using Healthy.Shared.Application.Identity;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Healthy.Shared.Infrastructure.Authentication;

/// <summary>
/// Extensions de configuration de l'authentification JWT Bearer (par exemple Keycloak / OIDC) pour les API et la Gateway.
/// </summary>
public static class AuthenticationServiceExtensions
{
    /// <summary>
    /// Clé de la section de configuration des paramètres d'authentification (Realms, Audience).
    /// </summary>
    public const string ConfigurationSectionName = "Authentication";

    /// <summary>Ancienne clé d'émetteur unique (realm <c>healthy</c>), supprimée à l'itération 11 : son renseignement fait échouer le démarrage (REV-11-006).</summary>
    public const string ObsoleteAuthorityKey = "Authentication:Authority";

    /// <summary>Clé de configuration de l'émetteur du realm des patients (<c>Authentication:Realms:Patients:Authority</c>).</summary>
    public const string PatientsAuthorityKey = "Authentication:Realms:Patients:Authority";

    /// <summary>Clé de configuration de l'émetteur du realm des professionnels (<c>Authentication:Realms:Professionals:Authority</c>).</summary>
    public const string ProfessionalsAuthorityKey = "Authentication:Realms:Professionals:Authority";

    /// <summary>Nom du schéma JWT Bearer du realm des patients.</summary>
    public const string PatientsScheme = "Patients";

    /// <summary>Nom du schéma JWT Bearer du realm des professionnels.</summary>
    public const string ProfessionalsScheme = "Professionals";

    /// <summary>
    /// Ajoute l'authentification JWT Bearer d'après la section de configuration « Authentication » (D7, itération 11) : un schéma JWT Bearer par émetteur
    /// configuré (<c>Realms:Patients:Authority</c>, <c>Realms:Professionals:Authority</c>), tous deux avec l'audience commune <c>Audience</c> (par exemple <c>healthy-api</c>),
    /// derrière le schéma <c>Bearer</c> qui choisit le schéma d'après l'émetteur (<c>iss</c>) du jeton. L'<c>Audience</c> est obligatoire dès qu'un émetteur est renseigné.
    /// Quand aucun émetteur n'est renseigné, le schéma <see cref="DevelopmentAuthenticationHandler"/> (identité configurable, D2) est utilisé
    /// <b>uniquement en environnement Development</b> (développement local sans Keycloak). Ailleurs, l'absence d'émetteur est une erreur de configuration et le
    /// démarrage échoue (REV-02-003).
    /// </summary>
    /// <param name="services">Collection de services.</param>
    /// <param name="configuration">Configuration (section <c>Authentication</c>).</param>
    /// <param name="environment">Environnement d'hébergement : sans émetteur, le schéma de développement (D2) n'est enregistré qu'en Development ; ailleurs le démarrage échoue (D3).</param>
    /// <exception cref="InvalidOperationException">L'ancienne clé <c>Authentication:Authority</c> est renseignée (REV-11-006), aucun émetteur n'est renseigné hors Development, ou <c>Authentication:Audience</c> est absent ou vide alors qu'un émetteur est renseigné (AN-07-09).</exception>
    public static IServiceCollection AddKeycloakJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var section = configuration.GetSection(ConfigurationSectionName);
        var audience = section["Audience"];

        // Sans ce refus, une surcharge de l'ancienne clé serait ignorée en silence et, en Development, les services basculeraient sur
        // l'identité de développement : un cas « Keycloak » serait joué sans Keycloak, avec un faux positif (REV-11-006).
        if (!string.IsNullOrWhiteSpace(configuration[ObsoleteAuthorityKey]))
            throw new InvalidOperationException(
                $"The configuration key '{ObsoleteAuthorityKey}' is obsolete and no longer read. Use {PatientsAuthorityKey} and {ProfessionalsAuthorityKey} instead.");

        var issuers = new List<(string Scheme, string Authority)>();
        AddIfConfigured(issuers, PatientsScheme, configuration[PatientsAuthorityKey]);
        AddIfConfigured(issuers, ProfessionalsScheme, configuration[ProfessionalsAuthorityKey]);

        if (issuers.Count == 0)
        {
            // Garde d'environnement (REV-02-003) : sans cette garde, un déploiement qui oublie les émetteurs exposerait tous les points d'accès.
            if (!environment.IsDevelopment())
                throw new InvalidOperationException(
                    $"At least one token issuer is required outside Development (current environment: '{environment.EnvironmentName}'). Set {PatientsAuthorityKey} and/or {ProfessionalsAuthorityKey} to the OIDC authority URL (e.g. https://auth.example.com/realms/professionals).");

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
                        options.PatientId = DevelopmentAuthenticationHandler.ParseId(
                            configuration[DevelopmentAuthenticationHandler.PatientIdConfigurationKey],
                            DevelopmentAuthenticationHandler.PatientIdConfigurationKey);
                        options.ProfessionalId = DevelopmentAuthenticationHandler.ParseId(
                            configuration[DevelopmentAuthenticationHandler.ProfessionalIdConfigurationKey],
                            DevelopmentAuthenticationHandler.ProfessionalIdConfigurationKey);
                    });
            services.AddHealthyAuthorizationPolicies();
            return services;
        }

        // AN-07-09 : sans audience, le jeton d'un autre client du même realm serait accepté ; l'audience est donc obligatoire avec un émetteur.
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException(
                "Authentication:Audience is required when a token issuer is set. Set it to the expected token audience (e.g. healthy-api).");

        var requireHttps = !string.Equals(
            configuration["Authentication:RequireHttpsMetadata"],
            "false",
            StringComparison.OrdinalIgnoreCase);

        var builder = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddPolicyScheme(JwtBearerDefaults.AuthenticationScheme, displayName: null, options =>
                options.ForwardDefaultSelector = context => SelectScheme(context, issuers));

        foreach (var (scheme, authority) in issuers)
        {
            builder.AddJwtBearer(scheme, options =>
            {
                options.Authority = authority;
                options.RequireHttpsMetadata = requireHttps;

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
        }

        services.AddSingleton<IClaimsTransformation, KeycloakRoleClaimsTransformation>();

        services.AddHealthyAuthorizationPolicies();

        return services;
    }

    private static void AddIfConfigured(List<(string Scheme, string Authority)> issuers, string scheme, string? authority)
    {
        if (!string.IsNullOrWhiteSpace(authority))
            issuers.Add((scheme, authority.Trim()));
    }

    /// <summary>
    /// Choisit le schéma JWT d'après le <b>chemin</b> de l'émetteur (<c>iss</c>) annoncé par le jeton (<c>/realms/&lt;nom&gt;</c>), comparé à celui de l'<c>Authority</c> sans tenir compte de l'hôte ni du port : en pile Docker l'<c>Authority</c> est l'URL interne de Keycloak alors que les jetons portent l'émetteur public (D24). Le jeton est lu sans validation, la sélection ne fait que router : la validation (émetteur des métadonnées, signature, audience, durée)
    /// reste celle du schéma choisi. Un jeton absent, illisible ou d'un émetteur inconnu est confié au premier schéma configuré, qui le refuse.
    /// </summary>
    private static string SelectScheme(HttpContext context, IReadOnlyList<(string Scheme, string Authority)> issuers)
    {
        var fallback = issuers[0].Scheme;

        var header = context.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return fallback;

        var token = header[prefix.Length..].Trim();
        var handler = new JsonWebTokenHandler();
        if (!handler.CanReadToken(token))
            return fallback;

        string? issuer;
        try
        {
            issuer = handler.ReadJsonWebToken(token).Issuer;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            // Trois segments base64url mais en-tête ou charge utile illisible, ou « iss » qui n'est pas une chaîne (REV-11-002) :
            // le schéma de repli refuse le jeton (401), sans exception dans le sélecteur.
            return fallback;
        }

        var issuerPath = PathOf(issuer);
        foreach (var (scheme, authority) in issuers)
        {
            if (issuerPath is not null && string.Equals(issuerPath, PathOf(authority), StringComparison.OrdinalIgnoreCase))
                return scheme;
        }

        return fallback;
    }

    // Chemin d'un émetteur (/realms/nom), barre finale ignorée ; null si la valeur n'est pas une URL absolue.
    private static string? PathOf(string? issuer) =>
        Uri.TryCreate(issuer, UriKind.Absolute, out var uri) ? uri.AbsolutePath.TrimEnd('/') : null;

    /// <summary>
    /// Enregistre la politique de repli (<c>RequireAuthenticatedUser</c>), les six politiques héritées du catalogue de <c>docs/SECURITE.md</c> (POL-001 à POL-006,
    /// inchangées) et le catalogue de la plateforme POL-100 à POL-193 (D8), ainsi que <see cref="ICurrentUser"/>, <see cref="IAccessGuard"/> et le port
    /// <see cref="IGuardianshipReader"/> (implémentation par défaut sans délégation, D9). Appelée dans tous les modes d'authentification (D1) : une seule définition des règles RBAC.
    /// </summary>
    /// <param name="services">Collection de services.</param>
    public static IServiceCollection AddHealthyAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddEstablishmentContextInfrastructure();
        services.TryAddScoped<ICurrentUser, CurrentUser>();
        services.TryAddSingleton<IGuardianshipReader, NoGuardianshipReader>();
        services.TryAddScoped<IAccessGuard, AccessGuard>();
        services.AddSingleton<IAuthorizationHandler, EstablishmentRoleHandler>();
        services.AddSingleton<IAuthorizationHandler, AnyOfHandler>();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())
            .AddPolicy(Policies.RequireAdmin, p => p.RequireRole(Roles.Admin))
            .AddPolicy(Policies.RequireDoctorOrNurse, p => p.RequireRole(Roles.Doctor, Roles.Nurse))
            .AddPolicy(Policies.RequireBillingStaff, p => p.RequireRole(Roles.Admin, Roles.BillingStaff))
            .AddPolicy(Policies.RequireReceptionistOrAbove, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist))
            .AddPolicy(Policies.RequireMedicalRecords, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse))
            .AddPolicy(Policies.RequireStaffMember, p => p.RequireRole(Roles.Admin, Roles.Doctor, Roles.Nurse, Roles.Receptionist, Roles.BillingStaff))
            // Catalogue de la plateforme (sécurité § 4).
            .AddPolicy(Policies.Public, p => p.RequireAssertion(_ => true))
            .AddPolicy(Policies.ProviderWebhook, p => p.RequireAssertion(_ => true))
            .AddPolicy(Policies.AuthenticatedSelf, p => p.RequireAuthenticatedUser())
            .AddPolicy(Policies.CreateEstablishment, p => p.RequireRole(Roles.Professional))
            .AddPolicy(Policies.ManageEstablishment, p => InEstablishment(p, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.PatientSelf, p => p.RequireRole(Roles.Patient))
            .AddPolicy(Policies.ReadEstablishmentPatients, p => InEstablishment(p, Roles.Practitioner, Roles.Replacement, Roles.Secretary, Roles.Reception))
            .AddPolicy(Policies.RegisterEstablishmentPatient, p => InEstablishment(p, Roles.Secretary, Roles.Reception))
            .AddPolicy(Policies.ProfessionalSelf, p => p.RequireRole(Roles.Professional))
            .AddPolicy(Policies.ManageActs, p => InEstablishment(p, Roles.Practitioner, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.BookAppointment, p => PatientOrEstablishment(p, Roles.Secretary, Roles.Reception))
            .AddPolicy(Policies.ReadAppointment, p => PatientOrEstablishment(p, Roles.Practitioner, Roles.Replacement, Roles.Secretary, Roles.Reception, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.ChangeAppointment, p => PatientOrEstablishment(p, Roles.Practitioner, Roles.Replacement, Roles.Secretary, Roles.Reception))
            .AddPolicy(Policies.ReadAgenda, p => InEstablishment(p, Roles.Practitioner, Roles.Replacement, Roles.Secretary, Roles.Reception, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.ManageAvailability, p => InEstablishment(p, Roles.Practitioner, Roles.Secretary, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.ManageReception, p => InEstablishment(p, Roles.Reception, Roles.Secretary))
            .AddPolicy(Policies.ConductAppointment, p => InEstablishment(p, Roles.Practitioner, Roles.Replacement))
            .AddPolicy(Policies.PayAppointment, p => p.RequireRole(Roles.Patient))
            .AddPolicy(Policies.ReadPayment, p => PatientOrEstablishment(p, Roles.EstablishmentBilling, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.ManagePayments, p => InEstablishment(p, Roles.EstablishmentBilling, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.ManageBilling, p => InEstablishment(p, Roles.EstablishmentBilling, Roles.Reception, Roles.EstablishmentAdmin))
            .AddPolicy(Policies.VerifyAccounts, p => p.RequireRole(Roles.Verifier, Roles.PlatformAdmin))
            .AddPolicy(Policies.ReadVerificationDocument, p => p.RequireRole(Roles.Verifier, Roles.PlatformAdmin, Roles.Professional))
            .AddPolicy(Policies.AdministerPlatform, p => p.RequireRole(Roles.PlatformAdmin))
            .AddPolicy(Policies.SupportAccounts, p => p.RequireRole(Roles.Support, Roles.PlatformAdmin));

        return services;
    }

    /// <summary>Exige l'un des rôles dans l'établissement actif.</summary>
    private static void InEstablishment(AuthorizationPolicyBuilder policy, params string[] roles) =>
        policy.RequireAuthenticatedUser().AddRequirements(new EstablishmentRoleRequirement(roles));

    /// <summary>Exige le rôle <c>patient</c> (realm) ou l'un des rôles dans l'établissement actif (<see cref="AnyOfRequirement"/>).</summary>
    private static void PatientOrEstablishment(AuthorizationPolicyBuilder policy, params string[] roles) =>
        policy.RequireAuthenticatedUser().AddRequirements(new AnyOfRequirement(
            new RolesAuthorizationRequirement([Roles.Patient]),
            new EstablishmentRoleRequirement(roles)));
}
