using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Healthy.Staff.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Staff.IntegrationTests.Infrastructure;

/// <summary>
/// Authentification de test de la plateforme : le jeton de Keycloak est remplacé par des en-têtes (<c>X-Test-Sub</c>, <c>X-Test-Email</c>, <c>X-Test-Roles</c>,
/// <c>X-Test-Platform-Roles</c>, <c>X-Test-Establishments</c> : JSON du claim <c>establishments</c>, <c>X-Test-Professional-Id</c>).
/// </summary>
public sealed class PlatformTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PlatformTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Sub", out var sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", sub.ToString()), new(ClaimTypes.Name, sub.ToString()) };
        if (Request.Headers.TryGetValue("X-Test-Email", out var email))
            claims.Add(new Claim("email", email.ToString()));
        if (Request.Headers.TryGetValue("X-Test-Professional-Id", out var professionalId))
            claims.Add(new Claim("professional_id", professionalId.ToString()));
        foreach (var role in Split("X-Test-Roles"))
            claims.Add(new Claim(ClaimTypes.Role, role));
        foreach (var role in Split("X-Test-Platform-Roles"))
            claims.Add(new Claim("platform_roles", role));
        if (Request.Headers.TryGetValue("X-Test-Establishments", out var establishments))
            claims.Add(new Claim("establishments", establishments.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    private IEnumerable<string> Split(string header) =>
        Request.Headers.TryGetValue(header, out var value)
            ? value.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : [];
}

/// <summary>
/// Fabrique de l'API Staff pour les scénarios de la plateforme : la base est migrée sous <c>healthy_migrator</c>, l'API tourne sous <c>healthy_app</c> (RLS) ; le courtier
/// est optionnel (les consommateurs ne démarrent qu'avec une chaîne RabbitMQ).
/// </summary>
public sealed class PlatformStaffApiFactory(StaffDatabase database, string rabbitConnectionString = "", string exchange = "", string? keycloakBaseUrl = null)
    : ApiFactoryBase<Program, StaffDbContext>(database.AppConnectionString, rabbitConnectionString, exchange)
{
    protected override bool UseTestAuthentication => false;

    /// <summary>La base est migrée sous le rôle propriétaire : <c>healthy_app</c> n'a pas le droit de créer dans le schéma.</summary>
    protected override string MigrationConnectionString => PostgreSqlFixture.ToMigratorConnectionString(database.AdminConnectionString);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Invitations:BaseUrl", "https://pro.example.org/invitation");
        // Synchronisation des claims : simulateur par défaut, Keycloak réel quand l'URL du conteneur est fournie (D7).
        builder.UseSetting("Keycloak:Admin:Provider", keycloakBaseUrl is null ? "Simulator" : "Http");
        if (keycloakBaseUrl is not null)
        {
            builder.UseSetting("Keycloak:Admin:BaseUrl", keycloakBaseUrl);
            builder.UseSetting("Keycloak:Admin:Realm", KeycloakFixture.Realm);
            builder.UseSetting("Keycloak:Admin:ClientId", KeycloakFixture.StaffAdminClientId);
            builder.UseSetting("Keycloak:Admin:ClientSecret", KeycloakFixture.StaffAdminClientSecret);
        }
        builder.ConfigureTestServices(services =>
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = PlatformTestAuthenticationHandler.SchemeName;
                    options.DefaultAuthenticateScheme = PlatformTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = PlatformTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = PlatformTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, PlatformTestAuthenticationHandler>(PlatformTestAuthenticationHandler.SchemeName, _ => { }));
    }
}

/// <summary>Identité de test : sujet, adresse, rôles du realm, rôles de plateforme, établissements du claim et établissement actif.</summary>
public sealed record TestIdentity(
    string Subject,
    string Email = "",
    string Roles = "professional",
    string PlatformRoles = "",
    string? EstablishmentsJson = null,
    Guid? ActiveEstablishment = null,
    Guid? ProfessionalId = null)
{
    /// <summary>Un professionnel simple (sans appartenance).</summary>
    public static TestIdentity Professional(string subject, string email, Guid? professionalId = null) => new(subject, email, ProfessionalId: professionalId);

    /// <summary>Un membre de l'établissement donné, qui l'a pour établissement actif, avec les rôles indiqués.</summary>
    public static TestIdentity Member(string subject, string email, Guid establishmentId, string role, Guid? professionalId = null) => new(
        subject,
        email,
        "professional",
        string.Empty,
        $"[{{\"id\":\"{establishmentId}\",\"roles\":[\"{role}\"]}}]",
        establishmentId,
        professionalId);

    /// <summary>Aucune identité (requête anonyme).</summary>
    public static TestIdentity Anonymous { get; } = new(string.Empty);

    /// <summary>Une vérificatrice de la plateforme.</summary>
    public static TestIdentity Verifier { get; } = new("kc-verifier", "verifier@seneya.example", "verifier", "verifier");

    /// <summary>Un administrateur de la plateforme.</summary>
    public static TestIdentity PlatformAdmin { get; } = new("kc-platform-admin", "admin@seneya.example", "platform_admin", "platform_admin");

    /// <summary>Un agent de support.</summary>
    public static TestIdentity Support { get; } = new("kc-support", "support@seneya.example", "support", "support");
}

/// <summary>Envoi de requêtes sous une identité de test.</summary>
public static class PlatformClientExtensions
{
    public static async Task<HttpResponseMessage> SendAsAsync(this HttpClient client, TestIdentity identity, HttpMethod method, string url, object? body = null, bool idempotent = false)
    {
        using var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(identity.Subject))
        {
            request.Headers.Add("X-Test-Sub", identity.Subject);
            if (identity.Email.Length > 0)
                request.Headers.Add("X-Test-Email", identity.Email);
            if (identity.Roles.Length > 0)
                request.Headers.Add("X-Test-Roles", identity.Roles);
            if (identity.PlatformRoles.Length > 0)
                request.Headers.Add("X-Test-Platform-Roles", identity.PlatformRoles);
            if (identity.EstablishmentsJson is not null)
                request.Headers.Add("X-Test-Establishments", identity.EstablishmentsJson);
            if (identity.ProfessionalId is { } professionalId)
                request.Headers.Add("X-Test-Professional-Id", professionalId.ToString());
        }

        if (identity.ActiveEstablishment is { } active)
            request.Headers.Add("X-Establishment-Id", active.ToString());
        if (idempotent)
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);

        return await client.SendAsync(request);
    }
}
