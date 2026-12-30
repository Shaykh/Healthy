using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Healthy.E2E.Tests;

/// <summary>
/// Joue le flux d'inscription et de connexion par code SMS du realm <c>patients</c> (client <c>healthy-patient-web</c>, code
/// d'autorisation avec PKCE) par HTTP, sans navigateur, et lit le code par la ressource du simulateur
/// (<c>GET /realms/patients/sms-simulator/messages?phone=…</c>, D4). Même mécanique que <c>SmsOtpFlowIT</c> (Keycloak, Java).
/// </summary>
public static partial class PatientOtpLogin
{
    private const string ClientId = "healthy-patient-web";

    /// <summary>Adresse de retour du client web patient : <c>E2E__PatientRedirectUri</c>, sinon celle du développement ; elle doit être admise par le realm visé.</summary>
    private static readonly string RedirectUri = ResolveRedirectUri(Environment.GetEnvironmentVariable);

    internal static string ResolveRedirectUri(Func<string, string?> setting) =>
        setting("E2E__PatientRedirectUri") ?? "http://localhost:4201/callback";

    [GeneratedRegex("<form[^>]*action=\"([^\"]*)\"")]
    private static partial Regex FormAction();

    [GeneratedRegex(@"(?<!\d)(\d{6})(?!\d)")]
    private static partial Regex SixDigits();

    /// <summary>Numéro ivoirien fictif jamais utilisé (<c>+225</c> suivi de 10 chiffres, RG-001) : le compte est créé à la vérification du code.</summary>
    public static string NewPhoneNumber() => $"+225{RandomNumberGenerator.GetInt32(1_000_000_000, int.MaxValue)}";

    /// <summary>Parcourt le flux jusqu'à la redirection finale et renvoie le jeton d'accès du realm <c>patients</c>.</summary>
    public static async Task<string> SignInAsync(string keycloakBaseUrl, string phone) =>
        (await SignInWithTokensAsync(keycloakBaseUrl, phone)).AccessToken;

    /// <summary>Jetons d'une session du realm <c>patients</c>.</summary>
    public sealed record Tokens(string AccessToken, string RefreshToken);

    /// <summary>
    /// Renouvelle une session par son jeton de rafraîchissement (client public <c>healthy-patient-web</c>). Renvoie le statut HTTP et, si le
    /// renouvellement est accepté, les nouveaux jetons ; <c>400</c> (<c>invalid_grant</c>) quand la session a été révoquée.
    /// </summary>
    public static async Task<(HttpStatusCode Status, Tokens? Tokens)> RefreshAsync(string keycloakBaseUrl, string refreshToken)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = ClientId,
            ["refresh_token"] = refreshToken
        });
        using var response = await http.PostAsync($"{keycloakBaseUrl}/realms/patients/protocol/openid-connect/token", form);
        if (response.StatusCode != HttpStatusCode.OK)
            return (response.StatusCode, null);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (response.StatusCode, new Tokens(doc.RootElement.GetProperty("access_token").GetString()!, doc.RootElement.GetProperty("refresh_token").GetString()!));
    }

    /// <summary>Confie une session à <paramref name="tokens"/> (renouvellement par son jeton de rafraîchissement) et renvoie son jeton d'accès.</summary>
    public static string Track(Seed.SeedTokens tokens, string keycloakBaseUrl, Tokens session) =>
        tokens.Track(new Seed.IssuedToken(session.AccessToken, session.RefreshToken), async current =>
        {
            var (status, renewed) = await RefreshAsync(keycloakBaseUrl, current.RefreshToken!);
            return renewed is null
                ? throw new InvalidOperationException($"Patient token renewal failed ({(int)status}).")
                : new Seed.IssuedToken(renewed.AccessToken, renewed.RefreshToken);
        });

    /// <summary>Parcourt le flux jusqu'à la redirection finale et renvoie les jetons d'accès et de rafraîchissement du realm <c>patients</c>.</summary>
    public static async Task<Tokens> SignInWithTokensAsync(string keycloakBaseUrl, string phone)
    {
        var realmUrl = $"{keycloakBaseUrl}/realms/patients";
        using var handler = new LoopbackCookieHandler();
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };

        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var authUrl = $"{realmUrl}/protocol/openid-connect/auth?client_id={ClientId}&redirect_uri={Uri.EscapeDataString(RedirectUri)}"
            + $"&response_type=code&scope=openid&state=e2e&code_challenge={challenge}&code_challenge_method=S256";

        var page = await FollowAsync(http, await http.GetAsync(authUrl));
        var phonePage = await FollowAsync(http, await PostFormAsync(http, page.FormAction, new() { ["phone"] = phone }));
        if (!phonePage.Body.Contains("kc-sms-code-form", StringComparison.Ordinal))
            throw new InvalidOperationException("The SMS code form was not displayed after the phone number was submitted.");

        var code = await ReadCodeAsync(keycloakBaseUrl, phone);
        var final = await FollowAsync(http, await PostFormAsync(http, phonePage.FormAction, new() { ["code"] = code }));
        if (final.RedirectLocation is null)
            throw new InvalidOperationException("The sign-in did not end with the redirection to the application.");

        var authorizationCode = System.Web.HttpUtility.ParseQueryString(new Uri(final.RedirectLocation).Query)["code"]
            ?? throw new InvalidOperationException("The final redirection carries no authorization code.");
        using var tokenForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["code"] = authorizationCode,
            ["code_verifier"] = verifier
        });
        using var tokenResponse = await http.PostAsync($"{realmUrl}/protocol/openid-connect/token", tokenForm);
        var content = await tokenResponse.Content.ReadAsStringAsync();
        if (tokenResponse.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"Token request failed ({(int)tokenResponse.StatusCode}): {content}");
        using var doc = JsonDocument.Parse(content);
        return new Tokens(doc.RootElement.GetProperty("access_token").GetString()!, doc.RootElement.GetProperty("refresh_token").GetString()!);
    }

    /// <summary>Lit le dernier code envoyé au numéro par le simulateur (le plus récent message est le dernier de la liste).</summary>
    public static async Task<string> ReadCodeAsync(string keycloakBaseUrl, string phone)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var url = $"{keycloakBaseUrl}/realms/patients/sms-simulator/messages?phone={Uri.EscapeDataString(phone)}";
        using var response = await http.GetAsync(url);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"The SMS simulator answered {(int)response.StatusCode}.");
        using var messages = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var last = messages.RootElement.EnumerateArray().LastOrDefault();
        var match = SixDigits().Match(last.ValueKind == JsonValueKind.Object ? last.GetProperty("message").GetString() ?? "" : "");
        return match.Success ? match.Groups[1].Value : throw new InvalidOperationException("No code found in the last simulated message.");
    }

    private sealed record Step(string Body, string? FormAction, string? RedirectLocation);

    private static Task<HttpResponseMessage> PostFormAsync(HttpClient http, string? action, Dictionary<string, string> fields) =>
        http.PostAsync(action ?? throw new InvalidOperationException("No form to submit."), new FormUrlEncodedContent(fields));

    /// <summary>Suit les redirections à la main jusqu'à une page (formulaire lu) ou jusqu'à la redirection vers l'application (non suivie).</summary>
    private static async Task<Step> FollowAsync(HttpClient http, HttpResponseMessage response)
    {
        for (var hop = 0; hop < 10; hop++)
        {
            var location = response.Headers.Location;
            if ((int)response.StatusCode / 100 != 3 || location is null)
            {
                var body = await response.Content.ReadAsStringAsync();
                var match = FormAction().Match(body);
                return new Step(body, match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null, null);
            }

            var target = location.IsAbsoluteUri ? location : new Uri(response.RequestMessage!.RequestUri!, location);
            if (target.AbsoluteUri.StartsWith(RedirectUri, StringComparison.Ordinal))
                return new Step(string.Empty, null, target.AbsoluteUri);
            response = await http.GetAsync(target);
        }

        throw new InvalidOperationException("Too many redirects.");
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
