using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Healthy.Patient.IntegrationTests.Infrastructure;

/// <summary>Jetons obtenus par le parcours d'autorisation (code et PKCE) du realm <c>patients</c>.</summary>
public sealed record OtpTokens(string AccessToken, string RefreshToken, JsonElement Claims);

/// <summary>
/// Navigateur minimal de test : joue la connexion par numéro de téléphone et code SMS (OTP) du client public <c>healthy-patient-web</c> contre le Keycloak du dépôt, en suivant les
/// redirections à la main (même principe que <c>OidcBrowser</c> des tests Java du fournisseur). Le code est lu par le simulateur de SMS
/// (<c>GET /realms/patients/sms-simulator/messages?phone=…</c>, développement et tests seulement). Aucun flux supplémentaire n'est activé dans le realm.
/// </summary>
public sealed partial class OtpBrowser
{
    /// <summary>Client public du realm.</summary>
    public const string ClientId = "healthy-patient-web";

    private const string RedirectUri = "http://localhost:4201/callback";

    private readonly string _baseUrl;
    private readonly HttpClient _http;
    private readonly string _verifier;
    private string _formAction = string.Empty;

    /// <summary>Crée un navigateur (jeu de cookies propre) dirigé vers <paramref name="baseUrl"/>.</summary>
    public OtpBrowser(string baseUrl)
    {
        _baseUrl = baseUrl;
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true, CookieContainer = new CookieContainer() });
        _verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
    }

    /// <summary>Se connecte avec <paramref name="phone"/> (le compte est créé à la première connexion) et renvoie les jetons.</summary>
    public async Task<OtpTokens> LoginAsync(string phone)
    {
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(_verifier)));
        var url = $"{_baseUrl}/realms/patients/protocol/openid-connect/auth?client_id={ClientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}&response_type=code&scope=openid&state=s&code_challenge={challenge}&code_challenge_method=S256";
        await FollowAsync(await _http.GetAsync(url));
        var codePage = await FollowAsync(await SubmitAsync(new Dictionary<string, string> { ["phone"] = phone }));
        if (!codePage.Body.Contains("kc-sms-code-form", StringComparison.Ordinal))
            throw new InvalidOperationException("The code form was not shown after submitting the phone number.");

        var final = await FollowAsync(await SubmitAsync(new Dictionary<string, string> { ["code"] = await ReadCodeAsync(phone) }));
        if (final.Location is null)
            throw new InvalidOperationException("The sign-in did not end with a redirect to the application: " + final.Body);

        return await ExchangeAsync(final.Location);
    }

    /// <summary>Échange un jeton de rafraîchissement : renvoie le statut HTTP et le corps JSON de la réponse du point de terminaison de jeton.</summary>
    public async Task<(HttpStatusCode Status, string Body)> RefreshAsync(string refreshToken)
    {
        using var response = await _http.PostAsync(
            $"{_baseUrl}/realms/patients/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["client_id"] = ClientId, ["refresh_token"] = refreshToken }));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<string> ReadCodeAsync(string phone)
    {
        var messages = await _http.GetStringAsync($"{_baseUrl}/realms/patients/sms-simulator/messages?phone={Uri.EscapeDataString(phone)}");
        var last = JsonDocument.Parse(messages).RootElement.EnumerateArray().Last().GetProperty("message").GetString()!;
        return CodePattern().Match(last).Groups[1].Value;
    }

    private Task<HttpResponseMessage> SubmitAsync(Dictionary<string, string> fields) =>
        _http.PostAsync(_formAction, new FormUrlEncodedContent(fields));

    private async Task<OtpTokens> ExchangeAsync(string redirect)
    {
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(redirect).Query);
        using var response = await _http.PostAsync(
            $"{_baseUrl}/realms/patients/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = ClientId,
                ["redirect_uri"] = RedirectUri,
                ["code"] = query["code"]!,
                ["code_verifier"] = _verifier
            }));
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Token request failed: {(int)response.StatusCode} {body}");

        var tokens = JsonDocument.Parse(body).RootElement;
        var access = tokens.GetProperty("access_token").GetString()!;
        var payload = access.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return new OtpTokens(access, tokens.GetProperty("refresh_token").GetString()!, JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone());
    }

    /// <summary>Suit les redirections jusqu'à la redirection vers l'application (non suivie) ou une page ; mémorise l'action du formulaire.</summary>
    private async Task<(string Body, string? Location)> FollowAsync(HttpResponseMessage first)
    {
        var current = first;
        for (var hop = 0; hop < 10; hop++)
        {
            var location = current.Headers.Location?.ToString();
            if ((int)current.StatusCode / 100 != 3 || location is null)
            {
                var body = await current.Content.ReadAsStringAsync();
                var match = FormActionPattern().Match(body);
                if (match.Success)
                    _formAction = WebUtility.HtmlDecode(match.Groups[1].Value);
                return (body, null);
            }

            if (location.StartsWith(RedirectUri, StringComparison.Ordinal))
                return (string.Empty, location);

            current = await _http.GetAsync(new Uri(current.RequestMessage!.RequestUri!, location));
        }

        throw new InvalidOperationException("Too many redirects.");
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [GeneratedRegex("<form[^>]*action=\"([^\"]*)\"")]
    private static partial Regex FormActionPattern();

    [GeneratedRegex(@"(?<!\d)(\d{6})(?!\d)")]
    private static partial Regex CodePattern();
}
