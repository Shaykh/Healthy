using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Shared.Testing.Web;

/// <summary>
/// Schéma d'authentification des tests d'API (D4, itération 03) : les rôles sont lus dans l'en-tête <see cref="RolesHeader"/>
/// (liste séparée par des virgules, voir <see cref="HttpClientExtensions.WithRoles"/>).
/// </summary>
/// <remarks>
/// Sans en-tête, le résultat est <see cref="AuthenticateResult.NoResult"/> : l'utilisateur est anonyme et le challenge répond 401.
/// Avec l'en-tête, l'utilisateur est authentifié avec les rôles listés (403 sur les endpoints dont la policy exige un autre rôle).
/// </remarks>
public sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Nom du schéma d'authentification de test.</summary>
    public const string SchemeName = "Test";

    /// <summary>En-tête HTTP portant les rôles de l'utilisateur de test.</summary>
    public const string RolesHeader = "X-Test-Roles";

    /// <summary>Nom d'utilisateur de l'identité de test.</summary>
    public const string UserName = "test-user";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(RolesHeader, out var header))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new(ClaimTypes.Name, UserName) };
        foreach (var value in header)
        {
            var roles = (value ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        }

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
