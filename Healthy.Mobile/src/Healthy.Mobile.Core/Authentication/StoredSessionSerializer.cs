using System.Text.Json;

namespace Healthy.Mobile.Core.Authentication;

/// <summary>Représentation texte de <see cref="StoredSession"/> pour le stockage sécurisé ; une valeur illisible donne <see langword="null"/> (nouvelle connexion).</summary>
public static class StoredSessionSerializer
{
    /// <summary>Sérialise la session en JSON.</summary>
    public static string Serialize(StoredSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return JsonSerializer.Serialize(new Payload(session.RefreshToken, session.IssuedAtUtc));
    }

    /// <summary>Relit une session ; <see langword="null"/> si le texte est vide, corrompu ou incomplet.</summary>
    public static StoredSession? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(json);
            return payload is { RefreshToken.Length: > 0 } && payload.IssuedAtUtc != default
                ? new StoredSession(payload.RefreshToken, payload.IssuedAtUtc)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Payload(string? RefreshToken, DateTimeOffset IssuedAtUtc);
}
