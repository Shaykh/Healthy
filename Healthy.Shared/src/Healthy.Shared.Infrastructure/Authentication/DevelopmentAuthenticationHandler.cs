using System.Security.Claims;
using System.Text.Encodings.Web;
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
    /// Établissements dont l'identité de développement est membre (claim <c>establishments</c>, D10). Vide par défaut : aucun établissement actif possible.
    /// </summary>
    public IReadOnlyList<Guid> Establishments { get; set; } = [];
}

/// <summary>
/// Schéma d'authentification de développement (D2, itération 03) : en environnement Development sans <c>Authentication:Authority</c>,
/// chaque requête est authentifiée avec une identité fictive portant les rôles de <c>Authentication:Development:Roles</c>.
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

    /// <summary>Clé de configuration des établissements (UUID séparés par des virgules ; variable d'environnement <c>Authentication__Development__Establishments</c>).</summary>
    public const string EstablishmentsConfigurationKey = "Authentication:Development:Establishments";

    /// <summary>
    /// Convertit la valeur de <see cref="EstablishmentsConfigurationKey"/> en liste d'identifiants : séparateur virgule, espaces ignorés, éléments vides écartés ;
    /// liste vide si la valeur est absente ou vide.
    /// </summary>
    /// <param name="configured">Valeur brute de la configuration.</param>
    /// <exception cref="InvalidOperationException">Un élément n'est pas un UUID : le démarrage échoue plutôt que d'ignorer un établissement mal saisi.</exception>
    public static IReadOnlyList<Guid> ParseEstablishments(string? configured)
    {
        var values = (configured ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return values
            .Select(value => Guid.TryParse(value, out var id)
                ? id
                : throw new InvalidOperationException($"{EstablishmentsConfigurationKey} must be a comma-separated list of UUIDs; '{value}' is not a valid UUID."))
            .ToList();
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

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
