using System.Security.Claims;
using System.Text.Json;
using Healthy.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Convertit les claims de rôle Keycloak (<c>realm_access.roles</c>, <c>resource_access.&lt;audience&gt;.roles</c>) en
/// <c>ClaimTypes.Role</c> d'ASP.NET Core, afin que <c>[Authorize(Roles = "...")]</c> fonctionne.
/// </summary>
public sealed class KeycloakRoleClaimsTransformation : IClaimsTransformation
{
    private const string RealmAccessClaim = "realm_access";
    private const string ResourceAccessClaim = "resource_access";
    private const string PlatformRolesClaim = "platform_roles";

    private readonly IConfiguration _configuration;
    private readonly ILogger<KeycloakRoleClaimsTransformation> _logger;

    /// <summary>Initialise la transformation ; la configuration fournit l'audience (<c>Authentication:Audience</c>) des rôles de ressource.</summary>
    public KeycloakRoleClaimsTransformation(
        IConfiguration configuration,
        ILogger<KeycloakRoleClaimsTransformation> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Ne retient dans <c>platform_roles</c> que les rôles de plateforme connus (D5, D7 : le claim porte tous les rôles du realm), puis ajoute les claims
    /// <c>ClaimTypes.Role</c> déduits des claims Keycloak <c>realm_access</c>, <c>resource_access</c> et des rôles de plateforme retenus.
    /// Ne fait rien si l'utilisateur n'est pas authentifié ; l'ajout des rôles est ignoré si l'identité porte déjà un claim de rôle. Idempotente.
    /// </summary>
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not { IsAuthenticated: true })
            return Task.FromResult(principal);

        var identity = (ClaimsIdentity)principal.Identity;
        var platformRoles = RetainPlatformRoles(identity);

        if (identity.HasClaim(c => c.Type == ClaimTypes.Role))
            return Task.FromResult(principal);

        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddRealmRoles(identity, roles);
        AddResourceRoles(identity, roles);
        roles.UnionWith(platformRoles);

        foreach (var role in roles)
            identity.AddClaim(new Claim(ClaimTypes.Role, role));

        return Task.FromResult(principal);
    }

    /// <summary>Retire les valeurs de <c>platform_roles</c> qui ne sont pas des rôles de plateforme et renvoie celles qui restent.</summary>
    private static List<string> RetainPlatformRoles(ClaimsIdentity identity)
    {
        foreach (var claim in identity.FindAll(PlatformRolesClaim).Where(c => !Roles.PlatformRoles.Contains(c.Value)).ToList())
            identity.RemoveClaim(claim);

        return identity.FindAll(PlatformRolesClaim).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToList();
    }

    private void AddRealmRoles(ClaimsIdentity identity, HashSet<string> roles)
    {
        var realmAccess = identity.FindFirst(RealmAccessClaim)?.Value;
        if (string.IsNullOrEmpty(realmAccess))
            return;

        try
        {
            using var doc = JsonDocument.Parse(realmAccess);
            if (doc.RootElement.TryGetProperty("roles", out var rolesElement) && rolesElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in rolesElement.EnumerateArray())
                {
                    var value = role.GetString();
                    if (!string.IsNullOrEmpty(value))
                        roles.Add(value);
                }
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse realm_access claim for roles");
        }
    }

    private void AddResourceRoles(ClaimsIdentity identity, HashSet<string> roles)
    {
        var audience = _configuration[AuthenticationServiceExtensions.ConfigurationSectionName + ":Audience"]?.Trim();
        if (string.IsNullOrEmpty(audience))
            return;

        var resourceAccess = identity.FindFirst(ResourceAccessClaim)?.Value;
        if (string.IsNullOrEmpty(resourceAccess))
            return;

        try
        {
            using var doc = JsonDocument.Parse(resourceAccess);
            if (!doc.RootElement.TryGetProperty(audience, out var clientElement))
                return;
            if (!clientElement.TryGetProperty("roles", out var rolesElement) || rolesElement.ValueKind != JsonValueKind.Array)
                return;

            foreach (var role in rolesElement.EnumerateArray())
            {
                var value = role.GetString();
                if (!string.IsNullOrEmpty(value))
                    roles.Add(value);
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse resource_access claim for roles");
        }
    }
}
