using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Healthy.E2E.Tests.Seed;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// Mode d'authentification de la pile testée (voir <c>HEALTHY_AUTH_AUTHORITY</c> du compose « full », D25).
/// </summary>
public enum E2EAuthMode
{
    /// <summary>Schéma d'identité de développement : aucun jeton n'est exigé, toute requête est administrateur.</summary>
    Development,

    /// <summary>Jetons Keycloak : une requête sans jeton valide reçoit 401. Le jeton est obtenu par <i>password grant</i>.</summary>
    Keycloak
}

/// <summary>
/// Fixture partagée de tous les tests E2E (une seule instance par exécution, collection <see cref="E2ECollection"/>) : client HTTP
/// vers la Gateway, mode d'authentification (<c>E2E:AuthMode</c> ou variable <c>E2E__AuthMode</c>) et jeton Keycloak.
/// Chaque réglage peut être surchargé par une variable d'environnement <c>E2E__&lt;Nom&gt;</c> (priorité) ou par <c>appsettings.E2E.json</c>.
/// </summary>
public sealed class GatewayE2EFixture : IAsyncLifetime, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IConfiguration _config;
    private readonly Func<string, string?> _overrides;

    /// <summary>Client HTTP vers la Gateway, sans en-tête d'authentification.</summary>
    public HttpClient HttpClient { get; }

    /// <summary>Mode d'authentification de la pile (<c>E2E:AuthMode</c>, <see cref="E2EAuthMode.Keycloak"/> par défaut).</summary>
    public E2EAuthMode AuthMode { get; }

    /// <summary>
    /// Jeton d'accès envoyé aux requêtes authentifiées. Mode Keycloak : <c>E2E:BearerToken</c> s'il est renseigné, sinon obtenu par
    /// <i>password grant</i> à l'initialisation. Mode Development : toujours nul (aucun jeton n'est exigé).
    /// </summary>
    public string? BearerToken { get; private set; }

    /// <summary>
    /// Suivi des jetons obtenus ici : le Seed et les parcours les renouvellent avant expiration au moment de l'envoi. <see cref="SendAsync"/> fait de même
    /// pour le jeton par défaut (<see cref="BearerToken"/>), mais envoie tel quel un jeton imposé (les tests de refus en dépendent).
    /// </summary>
    public SeedTokens Tokens { get; } = new();

    /// <summary>Statut attendu pour une requête sans jeton sur une route protégée : 401 en mode Keycloak, 200 en mode Development.</summary>
    public HttpStatusCode UnauthenticatedStatus => AuthMode == E2EAuthMode.Keycloak ? HttpStatusCode.Unauthorized : HttpStatusCode.OK;

    public GatewayE2EFixture()
        : this(name => Environment.GetEnvironmentVariable($"E2E__{name}"))
    {
    }

    /// <summary>Réglages prioritaires injectables, pour les tests de la fixture elle-même (sans variable d'environnement globale).</summary>
    internal GatewayE2EFixture(Func<string, string?> overrides)
    {
        _overrides = overrides;
        _config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.E2E.json", optional: true)
            .Build();

        var baseUrl = Setting("GatewayBaseUrl", "http://localhost:5160").TrimEnd('/');

        var configuredMode = Setting("AuthMode", nameof(E2EAuthMode.Keycloak));
        if (!Enum.TryParse(configuredMode, ignoreCase: true, out E2EAuthMode mode))
            throw new InvalidOperationException($"E2E:AuthMode must be 'Development' or 'Keycloak' (got '{configuredMode}').");
        AuthMode = mode;

        var handler = new HttpClientHandler();
        if (baseUrl.StartsWith("https", StringComparison.OrdinalIgnoreCase))
            handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;

        HttpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(baseUrl),
            // Supérieur à l'ActivityTimeout de la Gateway (30 s) pour observer le 504 d'un backend lent.
            Timeout = TimeSpan.FromSeconds(60)
        };
        HttpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
    }

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        if (AuthMode == E2EAuthMode.Development)
            return;

        var configured = Setting("BearerToken", string.Empty);
        BearerToken = string.IsNullOrWhiteSpace(configured) ? await RequestTokenAsync() : configured.Trim();
    }

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// Envoie une requête à la Gateway. Avec <paramref name="authenticated"/>, ajoute le jeton Bearer (mode Keycloak) ;
    /// <paramref name="bearerToken"/> impose un jeton précis (par exemple invalide).
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        object? body = null,
        bool authenticated = true,
        string? bearerToken = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");

        var token = bearerToken;
        if (token is null && authenticated && BearerToken is not null)
            token = await Tokens.CurrentAsync(BearerToken);

        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await HttpClient.SendAsync(request);
    }

    /// <summary>Raccourci : requête GET authentifiée.</summary>
    public Task<HttpResponseMessage> GetAsync(string path, bool authenticated = true) =>
        SendAsync(HttpMethod.Get, path, authenticated: authenticated);

    private string Setting(string name, string defaultValue) =>
        _overrides(name)
        ?? _config[$"E2E:{name}"]
        ?? defaultValue;

    /// <summary>URL de base de Keycloak (<c>E2E:KeycloakBaseUrl</c>, <c>http://localhost:8080</c> par défaut).</summary>
    public string KeycloakBaseUrl => Setting("KeycloakBaseUrl", "http://localhost:8080").TrimEnd('/');

    /// <summary>Obtient un jeton d'accès par <i>password grant</i> sur l'utilisateur de test du realm de développement (AN-08).</summary>
    private Task<string> RequestTokenAsync() =>
        RequestProfessionalTokenAsync(Setting("KeycloakUsername", "e2e-admin"), Setting("KeycloakPassword", "e2e-dev-password"));

    /// <summary>
    /// Obtient un jeton d'accès du realm <c>professionals</c> pour un utilisateur de développement, par <i>password grant</i> du
    /// client <c>healthy-e2e</c> (seul client autorisé à ce flux). Le jeton porte les claims du realm (<c>establishments</c>, etc.).
    /// </summary>
    public async Task<string> RequestProfessionalTokenAsync(string username, string password) =>
        Tokens.Track(await IssueProfessionalTokenAsync(username, password), _ => IssueProfessionalTokenAsync(username, password));

    private async Task<IssuedToken> IssueProfessionalTokenAsync(string username, string password)
    {
        var tokenUrl = Setting("KeycloakTokenUrl", "http://localhost:8080/realms/professionals/protocol/openid-connect/token");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = Setting("KeycloakClientId", "healthy-e2e"),
            ["username"] = username,
            ["password"] = password
        });

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        using var response = await client.PostAsync(tokenUrl, form);
        var content = await response.Content.ReadAsStringAsync();
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"Keycloak token request failed ({(int)response.StatusCode}) at {tokenUrl}: {content}");

        using var doc = JsonDocument.Parse(content);
        return new IssuedToken(doc.RootElement.GetProperty("access_token").GetString()
            ?? throw new InvalidOperationException("Keycloak token response has no access_token."));
    }

    public void Dispose() => HttpClient.Dispose();
}
