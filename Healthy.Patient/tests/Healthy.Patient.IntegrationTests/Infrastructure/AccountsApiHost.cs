using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Patient.IntegrationTests.Infrastructure;

/// <summary>
/// Authentification de test des comptes patients : le jeton est remplacé par des en-têtes (<c>X-Test-Sub</c>, <c>X-Test-Patient-Id</c>, <c>X-Test-Phone</c> : claim <c>preferred_username</c>,
/// <c>X-Test-Roles</c>, <c>X-Test-Platform-Roles</c>, <c>X-Test-Iat</c> : secondes Unix).
/// </summary>
public sealed class AccountsTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AccountsTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Sub", out var sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", sub.ToString()), new(ClaimTypes.Name, sub.ToString()) };
        if (Request.Headers.TryGetValue("X-Test-Patient-Id", out var patientId))
            claims.Add(new Claim("patient_id", patientId.ToString()));
        if (Request.Headers.TryGetValue("X-Test-Phone", out var phone))
            claims.Add(new Claim("preferred_username", phone.ToString()));
        if (Request.Headers.TryGetValue("X-Test-Iat", out var iat))
            claims.Add(new Claim("iat", iat.ToString()));
        foreach (var role in Split("X-Test-Roles"))
            claims.Add(new Claim(ClaimTypes.Role, role));
        foreach (var role in Split("X-Test-Platform-Roles"))
            claims.Add(new Claim("platform_roles", role));

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    private IEnumerable<string> Split(string header) =>
        Request.Headers.TryGetValue(header, out var value)
            ? value.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : [];
}

/// <summary>Horloge de test réglable (suppression à l'échéance sans attendre 30 jours).</summary>
public sealed class SettableTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    /// <summary>Avance l'horloge.</summary>
    public void Advance(TimeSpan span) => _now += span;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;
}

/// <summary>
/// Fabrique de l'API Patient pour les comptes : base migrée sous <c>healthy_migrator</c>, API sous <c>healthy_app</c> (RLS), sans courtier, tâche de suppression
/// horaire désactivée (les tests l'exécutent à la main), horloge injectée, simulateur d'administration Keycloak ou Keycloak réel.
/// </summary>
public sealed class AccountsApiFactory(PatientDatabase database, TimeProvider clock, string? keycloakBaseUrl = null)
    : ApiFactoryBase<Program, PatientDbContext>(database.AppConnectionString, string.Empty, string.Empty)
{
    protected override bool UseTestAuthentication => false;

    protected override string MigrationConnectionString => PostgreSqlFixture.ToMigratorConnectionString(database.AdminConnectionString);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Patient:AccountDeletion:Enabled", "false");
        builder.UseSetting("Keycloak:Admin:Provider", keycloakBaseUrl is null ? "Simulator" : "Http");
        if (keycloakBaseUrl is not null)
        {
            builder.UseSetting("Keycloak:Admin:BaseUrl", keycloakBaseUrl);
            builder.UseSetting("Keycloak:Admin:Realm", PatientKeycloakFixture.Realm);
            builder.UseSetting("Keycloak:Admin:ClientId", PatientKeycloakFixture.AdminClientId);
            builder.UseSetting("Keycloak:Admin:ClientSecret", PatientKeycloakFixture.AdminClientSecret);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(clock);
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = AccountsTestAuthenticationHandler.SchemeName;
                    options.DefaultAuthenticateScheme = AccountsTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = AccountsTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = AccountsTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, AccountsTestAuthenticationHandler>(AccountsTestAuthenticationHandler.SchemeName, _ => { });
        });
    }
}

/// <summary>Identité de test : un patient (sujet, numéro, identifiant une fois le profil créé) ou un agent de support.</summary>
public sealed record TestCaller(string Subject, string Roles, string PlatformRoles = "", string? Phone = null, Guid? PatientId = null, long? Iat = null)
{
    /// <summary>Un patient dont le profil n'existe pas encore (premier appel).</summary>
    public static TestCaller NewPatient(string phone) => new("kc-" + Guid.NewGuid().ToString("N"), "patient", Phone: phone);

    /// <summary>Le même patient une fois son identifiant connu (jeton rafraîchi).</summary>
    public TestCaller WithId(Guid id) => this with { PatientId = id };

    /// <summary>Le même patient avec un jeton émis à l'instant Unix donné (reconnexion).</summary>
    public TestCaller IssuedAt(DateTimeOffset when) => this with { Iat = when.ToUnixTimeSeconds() };

    /// <summary>Un agent de support.</summary>
    public static TestCaller Support { get; } = new("kc-support", "support", "support");
}

/// <summary>Hôte jetable : base neuve, API démarrée, requêtes sous une identité de test.</summary>
public sealed class AccountsApiHost : IAsyncDisposable
{
    private readonly AccountsApiFactory _factory;

    private AccountsApiHost(AccountsApiFactory factory, PatientDatabase database, SettableTimeProvider clock, HttpClient client)
    {
        _factory = factory;
        Database = database;
        Clock = clock;
        Client = client;
    }

    /// <summary>Base de l'hôte.</summary>
    public PatientDatabase Database { get; }

    /// <summary>Horloge injectée dans l'API.</summary>
    public SettableTimeProvider Clock { get; }

    /// <summary>Client HTTP (sans identité : utiliser <see cref="SendAsync"/>).</summary>
    public HttpClient Client { get; }

    /// <summary>Services de l'API (résolution de gestionnaires, simulateur).</summary>
    public IServiceProvider Services => _factory.Services;

    /// <summary>Démarre l'API sur une base neuve.</summary>
    public static async Task<AccountsApiHost> StartAsync(PostgreSqlFixture postgres, string? keycloakBaseUrl = null)
    {
        var database = await PatientDatabase.CreateAsync(postgres);
        var clock = new SettableTimeProvider(DateTimeOffset.UtcNow);
        var factory = new AccountsApiFactory(database, clock, keycloakBaseUrl);
        return new AccountsApiHost(factory, database, clock, factory.CreateClient());
    }

    /// <summary>Envoie une requête sous l'identité donnée.</summary>
    public async Task<HttpResponseMessage> SendAsync(TestCaller caller, HttpMethod method, string url, object? body = null, bool idempotent = false)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-Sub", caller.Subject);
        request.Headers.Add("X-Test-Roles", caller.Roles);
        if (caller.PlatformRoles.Length > 0)
            request.Headers.Add("X-Test-Platform-Roles", caller.PlatformRoles);
        if (caller.Phone is not null)
            request.Headers.Add("X-Test-Phone", caller.Phone);
        if (caller.PatientId is { } id)
            request.Headers.Add("X-Test-Patient-Id", id.ToString());
        if (caller.Iat is { } iat)
            request.Headers.Add("X-Test-Iat", iat.ToString());
        if (idempotent)
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await Client.SendAsync(request);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
