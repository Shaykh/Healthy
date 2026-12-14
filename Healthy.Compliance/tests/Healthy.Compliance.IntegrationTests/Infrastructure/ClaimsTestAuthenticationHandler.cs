using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Compliance.IntegrationTests.Infrastructure;

/// <summary>
/// Schéma d'authentification des tests de Compliance : construit les claims lus par <c>ICurrentUser</c> à partir d'en-têtes
/// (rôles, identifiant professionnel, rôles de plateforme, appartenances aux établissements). Sans <see cref="RolesHeader"/>, l'utilisateur est anonyme.
/// </summary>
public sealed class ClaimsTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Nom du schéma.</summary>
    public const string SchemeName = "ComplianceTest";

    /// <summary>Rôles du royaume (liste séparée par des virgules).</summary>
    public const string RolesHeader = "X-Test-Roles";

    /// <summary>Identifiant Keycloak (<c>sub</c>).</summary>
    public const string SubjectHeader = "X-Test-Sub";

    /// <summary>Identifiant professionnel (<c>professional_id</c>).</summary>
    public const string ProfessionalHeader = "X-Test-Professional";

    /// <summary>Identifiant patient (<c>patient_id</c>).</summary>
    public const string PatientHeader = "X-Test-Patient";

    /// <summary>Rôles de plateforme (<c>platform_roles</c>, séparés par des virgules).</summary>
    public const string PlatformRolesHeader = "X-Test-Platform-Roles";

    /// <summary>Claim <c>establishments</c> au format JSON.</summary>
    public const string EstablishmentsHeader = "X-Test-Establishments";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(RolesHeader, out var roles))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", Request.Headers[SubjectHeader].FirstOrDefault() ?? "test-subject") };
        claims.AddRange(Split(roles.ToString()).Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(Split(Request.Headers[PlatformRolesHeader].ToString()).Select(role => new Claim("platform_roles", role)));
        if (Request.Headers.TryGetValue(ProfessionalHeader, out var professional) && !string.IsNullOrEmpty(professional))
            claims.Add(new Claim("professional_id", professional.ToString()));
        if (Request.Headers.TryGetValue(PatientHeader, out var patient) && !string.IsNullOrEmpty(patient))
            claims.Add(new Claim("patient_id", patient.ToString()));
        if (Request.Headers.TryGetValue(EstablishmentsHeader, out var establishments) && !string.IsNullOrEmpty(establishments))
            claims.Add(new Claim("establishments", establishments.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName, "sub", ClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    private static IEnumerable<string> Split(string value) =>
        value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
