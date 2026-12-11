using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Directory.IntegrationTests.Infrastructure;

/// <summary>
/// Authentification de test de Directory : le jeton de Keycloak est remplacé par des en-têtes (<c>X-Test-Sub</c>, <c>X-Test-Roles</c>, <c>X-Test-Platform-Roles</c>,
/// <c>X-Test-Establishments</c> : JSON du claim <c>establishments</c>), car l'authentification commune de test ne porte que des rôles.
/// </summary>
public sealed class DirectoryTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DirectoryTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Sub", out var sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", sub.ToString()), new(ClaimTypes.Name, sub.ToString()) };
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
/// Fabrique de l'API Directory : la base est migrée par l'appelant (<c>healthy_migrator</c>), l'API tourne sous <c>healthy_app</c> et lit les vues par
/// <c>healthy_directory_system</c> (<c>ConnectionStrings:DirectorySystem</c>).
/// </summary>
public sealed class DirectoryApiFactory(DirectoryDatabase database, string rabbitConnectionString = "", string exchange = "")
    : ApiFactoryBase<Program, DirectoryDbContext>(database.AppConnectionString, rabbitConnectionString, exchange)
{
    protected override bool UseTestAuthentication => false;

    // Le modèle de Directory porte une colonne geography : la migration de test a besoin de NetTopologySuite.
    /// <summary>La base est migrée sous le rôle propriétaire : <c>healthy_app</c> n'a pas le droit de créer dans le schéma.</summary>
    protected override string MigrationConnectionString => Healthy.Shared.Testing.Containers.PostgreSqlFixture.ToMigratorConnectionString(database.AdminConnectionString);

    protected override Action<Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder>? ConfigureNpgsql => npgsql => npgsql.UseNetTopologySuite();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ConnectionStrings:DirectorySystem", database.SystemConnectionString);
        builder.ConfigureTestServices(services =>
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = DirectoryTestAuthenticationHandler.SchemeName;
                    options.DefaultAuthenticateScheme = DirectoryTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = DirectoryTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = DirectoryTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, DirectoryTestAuthenticationHandler>(DirectoryTestAuthenticationHandler.SchemeName, _ => { }));
    }
}

/// <summary>Identité de test : sujet, rôles du realm, rôles de plateforme et établissements du claim.</summary>
public sealed record TestIdentity(string Subject, string Roles = "", string PlatformRoles = "", string? EstablishmentsJson = null, Guid? ActiveEstablishment = null)
{
    public static TestIdentity Anonymous { get; } = new(string.Empty);

    /// <summary>Un professionnel membre administrateur de l'établissement donné, qui l'a pour établissement actif.</summary>
    public static TestIdentity EstablishmentAdmin(string subject, Guid establishmentId) => new(
        subject,
        "professional",
        string.Empty,
        $"[{{\"id\":\"{establishmentId}\",\"roles\":[\"establishment_admin\"]}}]",
        establishmentId);

    /// <summary>Une vérificatrice de la plateforme.</summary>
    public static TestIdentity Verifier { get; } = new("kc-verifier", "verifier", "verifier");

    /// <summary>Un administrateur de la plateforme.</summary>
    public static TestIdentity PlatformAdmin { get; } = new("kc-platform-admin", "platform_admin", "platform_admin");

    /// <summary>Un agent du support (POL-193).</summary>
    public static TestIdentity Support { get; } = new("kc-support", "support", "support");
}

/// <summary>Envoi de requêtes sous une identité de test.</summary>
public static class DirectoryClientExtensions
{
    public static async Task<HttpResponseMessage> SendAsAsync(this HttpClient client, TestIdentity identity, HttpMethod method, string url, object? body = null, bool idempotent = false)
    {
        using var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(identity.Subject))
        {
            request.Headers.Add("X-Test-Sub", identity.Subject);
            if (identity.Roles.Length > 0)
                request.Headers.Add("X-Test-Roles", identity.Roles);
            if (identity.PlatformRoles.Length > 0)
                request.Headers.Add("X-Test-Platform-Roles", identity.PlatformRoles);
            if (identity.EstablishmentsJson is not null)
                request.Headers.Add("X-Test-Establishments", identity.EstablishmentsJson);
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
