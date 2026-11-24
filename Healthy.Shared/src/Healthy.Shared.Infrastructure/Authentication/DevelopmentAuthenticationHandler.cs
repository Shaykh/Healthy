using System.Security.Claims;
using System.Text.Encodings.Web;
using Healthy.Shared.Infrastructure.Authorization;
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

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
