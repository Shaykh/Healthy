using Duende.IdentityModel.Client;
using Duende.IdentityModel.OidcClient;
using Duende.IdentityModel.OidcClient.Browser;
using Healthy.Mobile.Core.Authentication;
using Microsoft.Extensions.Options;

namespace Healthy.Mobile.UI.Authentication;

/// <summary>
/// Connexion OIDC commune à Seneya (patients) et à Seneya Pro (professionnels), configurée par <see cref="HealthyAuthOptions"/> (realm, client, portée) : <c>Duende.IdentityModel.OidcClient</c>, code d'autorisation avec PKCE (S256), saisie des identifiants
/// (code SMS ou mot de passe et TOTP) dans le navigateur du système ; jeton de rafraîchissement hors ligne (<c>offline_access</c>) pour Seneya seulement, jamais pour Seneya Pro (REV-11-004). Les jetons ne sont jamais journalisés.
/// </summary>
public sealed class OidcAuthenticationService : IAuthenticationService
{
    /// <summary>Nom du client HTTP nommé utilisé par le client OIDC (fabrique de clients HTTP).</summary>
    public const string HttpClientName = "healthy-oidc";

    private readonly OidcClient _client;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly HealthyAuthOptions _options;

    public OidcAuthenticationService(IHttpClientFactory httpClientFactory, IOptions<HealthyAuthOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        var clientOptions = new OidcClientOptions
        {
            Authority = _options.Authority.TrimEnd('/'),
            ClientId = _options.ClientId,
            Scope = _options.Scope,
            RedirectUri = _options.RedirectUri,
            PostLogoutRedirectUri = _options.RedirectUri,
            Browser = new WebAuthenticatorBrowser(),
            HttpClientFactory = _ => httpClientFactory.CreateClient(HttpClientName),
        };
#if DEBUG
        // Pile de développement vue depuis l'émulateur ou le téléphone en USB (http://10.0.2.2:8080, http://localhost:8080) : la découverte en clair n'est admise qu'en Debug (D14).
        clientOptions.Policy.Discovery.RequireHttps = false;
#endif
        _client = new OidcClient(clientOptions);
    }

    public async Task<SignInResult> SignInAsync(CancellationToken cancellationToken = default)
    {
        var result = await _client.LoginAsync(new LoginRequest(), cancellationToken);
        if (!result.IsError && !string.IsNullOrEmpty(result.AccessToken) && !string.IsNullOrEmpty(result.RefreshToken))
        {
            return new SignInResult(SignInStatus.Succeeded, new AuthTokens(result.AccessToken, result.RefreshToken));
        }

        return new SignInResult(result.Error == nameof(BrowserResultType.UserCancel) ? SignInStatus.Cancelled : SignInStatus.Failed);
    }

    public async Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var result = await _client.RefreshTokenAsync(refreshToken, cancellationToken: cancellationToken);
        if (!result.IsError && !string.IsNullOrEmpty(result.AccessToken))
        {
            // Sans rotation côté serveur, la réponse peut ne pas répéter le jeton : l'ancien reste valable.
            var next = string.IsNullOrEmpty(result.RefreshToken) ? refreshToken : result.RefreshToken;
            return new RefreshResult(RefreshStatus.Succeeded, new AuthTokens(result.AccessToken, next));
        }

        // invalid_grant : session révoquée, expirée ou jeton inconnu (RFC 6749 § 5.2) ; toute autre erreur est transitoire.
        return new RefreshResult(result.Error is "invalid_grant" or "invalid_token" ? RefreshStatus.Refused : RefreshStatus.Unavailable);
    }

    public async Task SignOutAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        try
        {
            // Déconnexion directe de Keycloak par le jeton de rafraîchissement : termine la session côté serveur, sans navigateur.
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _options.ClientId,
                ["refresh_token"] = refreshToken,
            });
            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.PostAsync($"{_options.Authority.TrimEnd('/')}/protocol/openid-connect/logout", content, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Au mieux : la session locale est effacée par l'appelant, le serveur expirera la session seul (délai dépassé compris).
        }
    }
}
