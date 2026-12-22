using System.Text.Json;

namespace Healthy.Mobile.Core.Authentication;

/// <summary>
/// Lecture (sans vérification de signature : le serveur la vérifie) des claims d'un jeton d'accès, pour décider d'un rafraîchissement
/// ou attendre un claim (<c>patient_id</c> après la création du profil, D6). Aucune donnée n'est journalisée.
/// </summary>
public static class JwtClaims
{
    /// <summary>Date d'expiration (<c>exp</c>) du jeton, ou <see langword="null"/> si elle est absente ou si le jeton est illisible.</summary>
    public static DateTimeOffset? ExpiresAt(string? token)
    {
        var payload = Payload(token);
        if (payload is { } root && root.TryGetProperty("exp", out var exp) && exp.ValueKind == JsonValueKind.Number && exp.TryGetInt64(out var seconds))
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }

        return null;
    }

    /// <summary>Vrai si le jeton porte le claim <paramref name="name"/> avec une valeur non vide.</summary>
    public static bool HasClaim(string? token, string name)
    {
        var payload = Payload(token);
        if (payload is not { } root || !root.TryGetProperty(name, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
            JsonValueKind.Null or JsonValueKind.Undefined => false,
            _ => true,
        };
    }

    /// <summary>Valeur brute (JSON) du claim <paramref name="name"/>, ou <see langword="null"/> s'il est absent ou si le jeton est illisible.</summary>
    public static JsonElement? Claim(string? token, string name) =>
        Payload(token) is { } root && root.TryGetProperty(name, out var value) ? value.Clone() : null;

    private static JsonElement? Payload(string? token)
    {
        var parts = token?.Split('.');
        if (parts is not { Length: 3 })
        {
            return null;
        }

        try
        {
            var base64 = parts[1].Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
            using var document = JsonDocument.Parse(Convert.FromBase64String(base64));
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }
}
