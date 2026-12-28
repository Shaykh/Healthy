using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Healthy.Payment.Infrastructure.Provider;

/// <summary>Signature des notifications : HMAC-SHA256 hexadécimal minuscule de <c>&lt;horodatage&gt;.&lt;corps brut&gt;</c>, fenêtre de 5 minutes, comparaison à temps constant.</summary>
public static class WebhookSignature
{
    public const string SignatureHeader = "X-Payment-Signature";

    public const string TimestampHeader = "X-Payment-Timestamp";

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    public static string Compute(string secret, string timestamp, ReadOnlySpan<byte> body)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp + ".");
        var signed = new byte[prefix.Length + body.Length];
        prefix.CopyTo(signed, 0);
        body.CopyTo(signed.AsSpan(prefix.Length));
        return Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed));
    }

    public static bool Verify(string secret, string? signature, string? timestamp, ReadOnlySpan<byte> body, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(signature) || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            return false;
        if (Math.Abs(now.ToUnixTimeSeconds() - seconds) > (long)Window.TotalSeconds)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Compute(secret, timestamp, body)), Encoding.UTF8.GetBytes(signature));
    }
}
