using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Staff.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Staff.Infrastructure.Identity;

/// <summary>
/// Adaptateur HTTP de <see cref="IProfessionalIdentityAdmin"/> sur l'API d'administration de Keycloak 26 (D7). Authentification par le flux <i>client credentials</i> du client
/// confidentiel <c>healthy-staff-admin</c> (jeton mis en cache jusqu'à son expiration, renouvelé une fois sur un <c>401</c>). Les attributs sont écrits en lisant l'utilisateur complet
/// puis en le renvoyant modifié (les autres attributs sont préservés) ; une valeur déjà à jour n'est pas réécrite. <c>mfa_required</c> est un rôle de realm : le client n'a pas
/// <c>view-realm</c>, le rôle est donc retrouvé dans les listes <c>role-mappings/realm</c> de l'utilisateur. Le secret n'apparaît ni dans un journal ni dans un message d'exception.
/// </summary>
public sealed class KeycloakProfessionalIdentityAdmin : IProfessionalIdentityAdmin
{
    /// <summary>Nom du rôle de realm exigeant le second facteur (D6 de l'itération 11).</summary>
    public const string MfaRequiredRole = "mfa_required";

    /// <summary>
    /// Attribut posé avant d'attribuer <see cref="MfaRequiredRole"/> et effacé une fois les sessions fermées : il permet au rejeu de refaire une fermeture échouée alors que le
    /// rôle est déjà là. Déclaré dans le profil utilisateur du realm (administration seule), sans quoi Keycloak l'ignorerait.
    /// </summary>
    public const string LogoutPendingAttribute = "mfa_logout_pending";

    private static readonly TimeSpan TokenMargin = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly KeycloakAdminOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<KeycloakProfessionalIdentityAdmin> _logger;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    // Les deux files de synchronisation (inscription, appartenances) écrivent le même utilisateur : deux lectures-écritures concurrentes créaient deux valeurs pour
    // un même attribut (« error-invalid-multivalued-size » constaté à la passe d'intégration). Les écritures d'un utilisateur sont donc sérialisées dans le processus.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> _userLocks = new(StringComparer.Ordinal);
    private string? _token;
    private DateTimeOffset _tokenExpiresAt;

    /// <summary>Crée l'adaptateur.</summary>
    public KeycloakProfessionalIdentityAdmin(HttpClient http, IOptions<KeycloakAdminOptions> options, TimeProvider time, ILogger<KeycloakProfessionalIdentityAdmin> logger)
    {
        _http = http;
        _options = options.Value;
        _time = time;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task SetProfessionalIdAsync(string keycloakUserId, Guid professionalId, CancellationToken cancellationToken = default) =>
        SetAttributeAsync(keycloakUserId, "professional_id", professionalId.ToString(), cancellationToken);

    /// <inheritdoc />
    public Task SetEstablishmentsAsync(string keycloakUserId, IReadOnlyList<IdentityEstablishment> establishments, CancellationToken cancellationToken = default) =>
        SetAttributeAsync(
            keycloakUserId,
            EstablishmentClaims.ClaimType,
            EstablishmentClaims.Serialize(establishments.Select(e => new EstablishmentMembership(e.Id, e.Roles))),
            cancellationToken);

    /// <inheritdoc />
    public async Task SetMfaRequiredAsync(string keycloakUserId, bool required, CancellationToken cancellationToken = default)
    {
        var userLock = _userLocks.GetOrAdd(keycloakUserId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(cancellationToken);
        try
        {
            await ApplyMfaRequiredAsync(keycloakUserId, required, cancellationToken);
        }
        finally
        {
            userLock.Release();
        }
    }

    private async Task ApplyMfaRequiredAsync(string keycloakUserId, bool required, CancellationToken cancellationToken)
    {
        var mappings = $"users/{Uri.EscapeDataString(keycloakUserId)}/role-mappings/realm";
        if (required)
        {
            var available = await ReadRolesAsync($"{mappings}/available", keycloakUserId, cancellationToken);
            if (FindRole(available) is { } role)
            {
                await WriteAttributeAsync(keycloakUserId, LogoutPendingAttribute, "true", cancellationToken);
                await SendAsync(HttpMethod.Post, mappings, new JsonArray(role.DeepClone()), keycloakUserId, cancellationToken);
            }
            else
            {
                // Absent des rôles disponibles : soit déjà attribué, soit inexistant dans le realm.
                var assigned = await ReadRolesAsync(mappings, keycloakUserId, cancellationToken);
                if (FindRole(assigned) is null)
                    throw new IdentityAdminException($"The realm role '{MfaRequiredRole}' exists neither among the available nor among the assigned roles of the user.");
                if (!await IsLogoutPendingAsync(keycloakUserId, cancellationToken))
                    return;
            }

            // Les sessions ouvertes sans second facteur ne doivent pas survivre à l'obligation (les jetons d'accès déjà émis expirent sous 5 minutes).
            await SendAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(keycloakUserId)}/logout", null, keycloakUserId, cancellationToken);
            await WriteAttributeAsync(keycloakUserId, LogoutPendingAttribute, null, cancellationToken);
        }
        else
        {
            var assigned = await ReadRolesAsync(mappings, keycloakUserId, cancellationToken);
            if (FindRole(assigned) is { } role)
                await SendAsync(HttpMethod.Delete, mappings, new JsonArray(role.DeepClone()), keycloakUserId, cancellationToken);
        }
    }

    private static JsonNode? FindRole(JsonArray roles) =>
        roles.FirstOrDefault(role => string.Equals(role?["name"]?.GetValue<string>(), MfaRequiredRole, StringComparison.Ordinal));

    private async Task<JsonArray> ReadRolesAsync(string path, string keycloakUserId, CancellationToken cancellationToken) =>
        (await SendAsync(HttpMethod.Get, path, null, keycloakUserId, cancellationToken))?.AsArray() ?? [];

    private async Task SetAttributeAsync(string keycloakUserId, string name, string value, CancellationToken cancellationToken)
    {
        var userLock = _userLocks.GetOrAdd(keycloakUserId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(cancellationToken);
        try
        {
            await WriteAttributeAsync(keycloakUserId, name, value, cancellationToken);
        }
        finally
        {
            userLock.Release();
        }
    }

    private async Task<bool> IsLogoutPendingAsync(string keycloakUserId, CancellationToken cancellationToken)
    {
        var user = await SendAsync(HttpMethod.Get, $"users/{Uri.EscapeDataString(keycloakUserId)}", null, keycloakUserId, cancellationToken) as JsonObject;
        return user?["attributes"]?[LogoutPendingAttribute] is JsonArray { Count: > 0 };
    }

    /// <summary>Écrit l'attribut, ou l'efface si <paramref name="value"/> est <see langword="null"/>.</summary>
    private async Task WriteAttributeAsync(string keycloakUserId, string name, string? value, CancellationToken cancellationToken)
    {
        var path = $"users/{Uri.EscapeDataString(keycloakUserId)}";
        var user = await SendAsync(HttpMethod.Get, path, null, keycloakUserId, cancellationToken) as JsonObject
            ?? throw new IdentityAdminException("Keycloak returned an unexpected user representation.");

        var attributes = user["attributes"] as JsonObject;
        if (attributes is null)
        {
            attributes = [];
            user["attributes"] = attributes;
        }

        if (value is null)
        {
            if (!attributes.Remove(name))
                return;
        }
        else
        {
            if (attributes[name] is JsonArray { Count: 1 } current && current[0] is JsonValue existing && existing.TryGetValue<string>(out var text) && text == value)
                return;

            attributes[name] = new JsonArray(value);
        }
        await SendAsync(HttpMethod.Put, path, user, keycloakUserId, cancellationToken);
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
                throw new IdentityAdminException($"Keycloak user '{keycloakUserId}' or resource was not found ({(int)response.StatusCode}).");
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
