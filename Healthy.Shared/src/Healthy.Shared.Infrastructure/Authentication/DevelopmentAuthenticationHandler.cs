using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Infrastructure.Authentication;

/// <summary>
/// Options du schéma d'authentification de développement.
/// </summary>
public sealed class DevelopmentAuthenticationOptions : AuthenticationSchemeOptions
{
    /// <summary>
    /// Rôles attribués à l'identité de développement (claims <see cref="ClaimTypes.Role"/>).
    /// </summary>
    public IReadOnlyList<string> Roles { get; set; } = [Healthy.Shared.Infrastructure.Authorization.Roles.Admin];

    /// <summary>
    /// Établissements dont l'identité de développement est membre, avec leurs rôles (claim <c>establishments</c>, D10, D16). Vide par défaut : aucun établissement actif possible.
    /// </summary>
    public IReadOnlyList<EstablishmentMembership> Establishments { get; set; } = [];

    /// <summary>Identifiant patient de l'identité de développement (claim <c>patient_id</c>), ou <see langword="null"/>.</summary>
    public Guid? PatientId { get; set; }

    /// <summary>Identifiant professionnel de l'identité de développement (claim <c>professional_id</c>), ou <see langword="null"/>.</summary>
    public Guid? ProfessionalId { get; set; }
}

/// <summary>
/// Schéma d'authentification de développement (D2, itération 03) : en environnement Development sans émetteur configuré
/// (<c>Authentication:Realms:*:Authority</c>), chaque requête est authentifiée avec une identité fictive portant les rôles de <c>Authentication:Development:Roles</c>
/// et, si elles sont renseignées, les valeurs de <c>PatientId</c>, <c>ProfessionalId</c> et <c>Establishments</c> (D16).
/// Les politiques d'autorisation restent les politiques réelles : changer les rôles suffit pour exercer le RBAC en local.
/// </summary>
/// <remarks>
/// Ce schéma n'est jamais enregistré hors Development : <see cref="AuthenticationServiceExtensions.AddKeycloakJwtAuthentication"/> fait échouer
/// le démarrage dans ce cas (D3).
/// </remarks>
public sealed class DevelopmentAuthenticationHandler(
    IOptionsMonitor<DevelopmentAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<DevelopmentAuthenticationOptions>(options, logger, encoder)
{
    /// <summary>Nom du schéma d'authentification.</summary>
    public const string SchemeName = "Development";

    /// <summary>Nom d'utilisateur de l'identité de développement.</summary>
    public const string UserName = "development-user";

    /// <summary>Clé de configuration des rôles (chaîne séparée par des virgules ; variable d'environnement <c>Authentication__Development__Roles</c>).</summary>
    public const string RolesConfigurationKey = "Authentication:Development:Roles";

    /// <summary>
    /// Clé de configuration des établissements : tableau JSON du claim (<c>[{"id":"…","roles":["secretary"]}]</c>) ou ancien format (UUID séparés par des virgules, sans rôle) ;
    /// variable d'environnement <c>Authentication__Development__Establishments</c>.
    /// </summary>
    public const string EstablishmentsConfigurationKey = "Authentication:Development:Establishments";

    /// <summary>Clé de configuration de l'identifiant patient (UUID ; variable d'environnement <c>Authentication__Development__PatientId</c>).</summary>
    public const string PatientIdConfigurationKey = "Authentication:Development:PatientId";

    /// <summary>Clé de configuration de l'identifiant professionnel (UUID ; variable d'environnement <c>Authentication__Development__ProfessionalId</c>).</summary>
    public const string ProfessionalIdConfigurationKey = "Authentication:Development:ProfessionalId";

    /// <summary>
    /// Convertit la valeur de <see cref="EstablishmentsConfigurationKey"/> en appartenances. Une valeur commençant par <c>[</c> est lue comme le JSON du claim ;
    /// sinon c'est l'ancien format : séparateur virgule, espaces ignorés, éléments vides écartés, aucun rôle. Liste vide si la valeur est absente ou vide.
    /// </summary>
    /// <param name="configured">Valeur brute de la configuration.</param>
    /// <exception cref="InvalidOperationException">La valeur est mal formée : le démarrage échoue plutôt que d'ignorer un établissement mal saisi.</exception>
    public static IReadOnlyList<EstablishmentMembership> ParseEstablishments(string? configured)
    {
        var trimmed = (configured ?? string.Empty).Trim();
        if (trimmed.StartsWith('['))
        {
            try
            {
                return EstablishmentClaims.ParseMemberships(trimmed);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    $"{EstablishmentsConfigurationKey} must be a JSON array of {{\"id\":\"<uuid>\",\"roles\":[...]}} objects or a comma-separated list of UUIDs: {ex.Message}", ex);
            }
        }

        return trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => Guid.TryParse(value, out var id)
                ? new EstablishmentMembership(id, [])
                : throw new InvalidOperationException($"{EstablishmentsConfigurationKey} must be a comma-separated list of UUIDs; '{value}' is not a valid UUID."))
            .ToList();
    }

    /// <summary>Convertit un identifiant optionnel de la configuration en UUID ; <see langword="null"/> si la valeur est absente ou vide.</summary>
    /// <param name="configured">Valeur brute de la configuration.</param>
    /// <param name="key">Clé de configuration, citée dans le message d'erreur.</param>
    /// <exception cref="InvalidOperationException">La valeur n'est pas un UUID.</exception>
    public static Guid? ParseId(string? configured, string key)
    {
        if (string.IsNullOrWhiteSpace(configured))
            return null;

        return Guid.TryParse(configured.Trim(), out var id)
            ? id
            : throw new InvalidOperationException($"{key} must be a UUID; '{configured}' is not a valid UUID.");
    }

    /// <summary>
    /// Convertit la valeur de <see cref="RolesConfigurationKey"/> en liste de rôles : séparateur virgule, espaces ignorés, éléments vides écartés ;
    /// <c>admin</c> si la valeur est absente, vide ou ne contient aucun rôle.
    /// </summary>
    /// <param name="configured">Valeur brute de la configuration.</param>
    public static IReadOnlyList<string> ParseRoles(string? configured)
    {
        var roles = (configured ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        return roles.Count == 0 ? [Roles.Admin] : roles;
    }

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, UserName) };
        claims.AddRange(Options.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        if (Options.Establishments.Count > 0)
            claims.Add(new Claim(EstablishmentClaims.ClaimType, EstablishmentClaims.Serialize(Options.Establishments)));
        if (Options.PatientId is { } patientId)
            claims.Add(new Claim(EstablishmentClaims.PatientClaimType, patientId.ToString()));
        if (Options.ProfessionalId is { } professionalId)
            claims.Add(new Claim(EstablishmentClaims.ProfessionalClaimType, professionalId.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
