using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Healthy.Patient.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Patient.Infrastructure.Identity;

/// <summary>
/// Adaptateur HTTP de <see cref="IPatientIdentityAdmin"/> sur l'API d'administration de Keycloak 25 (D6). Authentification par le flux <i>client credentials</i> du client
/// confidentiel <c>healthy-patient-admin</c> du realm <c>patients</c> (jeton mis en cache jusqu'à son expiration, renouvelé une fois sur un <c>401</c>). Les attributs sont écrits
/// en lisant l'utilisateur complet puis en le renvoyant modifié (les autres attributs sont préservés) ; une valeur déjà à jour n'est pas réécrite. Le secret n'apparaît ni dans un
/// journal ni dans un message d'exception.
/// </summary>
public sealed class KeycloakPatientIdentityAdmin : IPatientIdentityAdmin
{
    private static readonly TimeSpan TokenMargin = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly KeycloakAdminOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<KeycloakPatientIdentityAdmin> _logger;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    // Les files de synchronisation écrivent le même utilisateur : les lectures-écritures d'un utilisateur sont sérialisées dans le processus (voir Staff).
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> _userLocks = new(StringComparer.Ordinal);
    private string? _token;
    private DateTimeOffset _tokenExpiresAt;

    /// <summary>Crée l'adaptateur.</summary>
    public KeycloakPatientIdentityAdmin(HttpClient http, IOptions<KeycloakAdminOptions> options, TimeProvider time, ILogger<KeycloakPatientIdentityAdmin> logger)
    {
        _http = http;
        _options = options.Value;
        _time = time;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task SetPatientIdAsync(string keycloakUserId, Guid patientId, CancellationToken cancellationToken = default) =>
        UpdateUserAsync(keycloakUserId, user => SetAttribute(user, "patient_id", patientId.ToString()), cancellationToken);

    /// <inheritdoc />
    public Task ChangePhoneAsync(string keycloakUserId, string newPhone, CancellationToken cancellationToken = default) =>
        UpdateUserAsync(
            keycloakUserId,
            user =>
            {
                var changed = SetAttribute(user, "phone_number", newPhone);
                if (!string.Equals(user["username"]?.GetValue<string>(), newPhone, StringComparison.Ordinal))
                {
                    user["username"] = newPhone;
                    changed = true;
                }

                return changed;
            },
            cancellationToken);

    /// <inheritdoc />
    public async Task LogoutAllSessionsAsync(string keycloakUserId, CancellationToken cancellationToken = default)
    {
        try
        {
            await SendAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(keycloakUserId)}/logout", null, keycloakUserId, cancellationToken);
        }
        catch (KeycloakNotFoundException exception)
        {
            throw new IdentityAdminException(exception.Message);
        }
    }

    /// <inheritdoc />
    public async Task DeleteUserAsync(string keycloakUserId, CancellationToken cancellationToken = default)
    {
        try
        {
            await SendAsync(HttpMethod.Delete, $"users/{Uri.EscapeDataString(keycloakUserId)}", null, keycloakUserId, cancellationToken);
        }
        catch (KeycloakNotFoundException)
        {
            // Rejeu : l'utilisateur est déjà supprimé.
        }
    }

    private static bool SetAttribute(JsonObject user, string name, string value)
    {
        var attributes = user["attributes"] as JsonObject;
        if (attributes is null)
        {
            attributes = [];
            user["attributes"] = attributes;
        }

        if (attributes[name] is JsonArray { Count: 1 } current && current[0] is JsonValue existing && existing.TryGetValue<string>(out var text) && text == value)
            return false;

        attributes[name] = new JsonArray(value);
        return true;
    }

    /// <summary>Lit l'utilisateur, applique <paramref name="mutate"/> (qui dit si quelque chose a changé) et ne renvoie l'utilisateur à Keycloak que si c'est le cas.</summary>
    private async Task UpdateUserAsync(string keycloakUserId, Func<JsonObject, bool> mutate, CancellationToken cancellationToken)
    {
        var userLock = _userLocks.GetOrAdd(keycloakUserId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(cancellationToken);
        try
        {
            var path = $"users/{Uri.EscapeDataString(keycloakUserId)}";
            try
            {
                var user = await SendAsync(HttpMethod.Get, path, null, keycloakUserId, cancellationToken) as JsonObject
                    ?? throw new IdentityAdminException("Keycloak returned an unexpected user representation.");
                if (mutate(user))
                    await SendAsync(HttpMethod.Put, path, user, keycloakUserId, cancellationToken);
            }
            catch (KeycloakNotFoundException exception)
            {
                throw new IdentityAdminException(exception.Message);
            }
        }
        finally
        {
            userLock.Release();
        }
    }

    /// <summary>Envoie une requête d'administration (jeton porteur) ; une seule reprise après un <c>401</c> (jeton expiré ou révoqué).</summary>
    private async Task<JsonNode?> SendAsync(HttpMethod method, string path, JsonNode? body, string keycloakUserId, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var token = await GetTokenAsync(cancellationToken);
            using var request = new HttpRequestMessage(method, AdminUri(path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null)
                request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

            using var response = await ExecuteAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                InvalidateToken(token);
                continue;
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new KeycloakNotFoundException($"Keycloak user '{keycloakUserId}' or resource was not found ({(int)response.StatusCode}).");
            if (!response.IsSuccessStatusCode)
                throw new IdentityAdminException($"Keycloak administration API answered {(int)response.StatusCode} on {method.Method}: {await ReadErrorAsync(response, cancellationToken)}");

            if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
                return null;
            return await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken: cancellationToken);
        }
    }

    /// <summary>Message d'erreur de Keycloak (champs <c>errorMessage</c> et <c>field</c>, jamais le corps brut), pour le diagnostic ; le secret du client n'y figure jamais.</summary>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken: cancellationToken);
            var message = body?["errorMessage"]?.GetValue<string>() ?? body?["error"]?.GetValue<string>() ?? "no error message";
            return body?["field"]?.GetValue<string>() is { } field ? $"{message} (field {field})" : message;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or NotSupportedException)
        {
            return "unreadable error body";
        }
    }

    private async Task<HttpResponseMessage> ExecuteAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new IdentityAdminException("Keycloak administration API is unreachable.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IdentityAdminException("Keycloak administration API timed out.", exception);
        }
        catch (JsonException exception)
        {
            throw new IdentityAdminException("Keycloak administration API returned an unreadable response.", exception);
        }
    }

    private Uri AdminUri(string path) => new($"{_options.BaseUrl.TrimEnd('/')}/admin/realms/{Uri.EscapeDataString(_options.Realm)}/{path}");

    private void InvalidateToken(string rejected)
    {
        if (_token == rejected)
            _token = null;
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ClientSecret))
            throw new IdentityAdminException("The Keycloak admin client secret is not configured (Keycloak:Admin:ClientSecret).");

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && _time.GetUtcNow() < _tokenExpiresAt)
                return _token;

            using var request = new HttpRequestMessage(
                HttpMethod.Post, new Uri($"{_options.BaseUrl.TrimEnd('/')}/realms/{Uri.EscapeDataString(_options.Realm)}/protocol/openid-connect/token"))
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _options.ClientId,
                    ["client_secret"] = _options.ClientSecret
                })
            };
            using var response = await ExecuteAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new IdentityAdminException($"Keycloak token endpoint answered {(int)response.StatusCode}.");

            var payload = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken: cancellationToken);
            var token = payload?["access_token"]?.GetValue<string>();
            if (string.IsNullOrEmpty(token))
                throw new IdentityAdminException("Keycloak token endpoint returned no access token.");

            var lifetime = TimeSpan.FromSeconds(payload?["expires_in"]?.GetValue<int>() ?? 60);
            _token = token;
            _tokenExpiresAt = _time.GetUtcNow() + lifetime - TokenMargin;
            _logger.LogDebug("Keycloak admin token acquired for client {ClientId}; valid for {Seconds} s.", _options.ClientId, (int)lifetime.TotalSeconds);
            return token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }
}

/// <summary>Ressource introuvable côté Keycloak (interne à l'adaptateur) : suppression rejouée, ou utilisateur inconnu converti en <see cref="IdentityAdminException"/>.</summary>
internal sealed class KeycloakNotFoundException(string message) : Exception(message);
