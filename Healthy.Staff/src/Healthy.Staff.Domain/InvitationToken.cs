using System.Security.Cryptography;
using System.Text;

namespace Healthy.Staff.Domain;

/// <summary>
/// Jeton d'invitation (RG-017). Forme : <c>&lt;identifiant d'établissement (32 caractères hexadécimaux)&gt;.&lt;partie aléatoire&gt;</c>. Le préfixe n'est pas secret : il
/// désigne l'établissement dont la RLS doit être positionnée pour lire l'invitation. Seule la partie aléatoire (256 bits) est hachée (SHA-256, hexadécimal) et
/// conservée, puis comparée en temps constant. Le jeton complet n'est jamais journalisé.
/// </summary>
public sealed record InvitationToken(string Value, string Hash)
{
    private const int SecretBytes = 32;

    /// <summary>Génère un jeton pour l'établissement donné.</summary>
    public static InvitationToken Generate(Guid establishmentId)
    {
        var secret = Base64Url(RandomNumberGenerator.GetBytes(SecretBytes));
        return new InvitationToken($"{establishmentId:N}.{secret}", HashSecret(secret));
    }

    /// <summary>Découpe un jeton ; renvoie <see langword="false"/> s'il est mal formé.</summary>
    public static bool TryParse(string? token, out Guid establishmentId, out string secret)
    {
        establishmentId = Guid.Empty;
        secret = string.Empty;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var separator = token.IndexOf('.', StringComparison.Ordinal);
        if (separator != 32 || separator == token.Length - 1)
            return false;
        if (!Guid.TryParseExact(token[..separator], "N", out establishmentId))
            return false;

        secret = token[(separator + 1)..];
        return true;
    }

    /// <summary>Empreinte SHA-256 (hexadécimal minuscule) de la partie aléatoire.</summary>
    public static string HashSecret(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>Compare, en temps constant, la partie aléatoire reçue à l'empreinte conservée.</summary>
    public static bool Matches(string? storedHash, string secret) =>
        storedHash is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(storedHash), Encoding.UTF8.GetBytes(HashSecret(secret)));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
