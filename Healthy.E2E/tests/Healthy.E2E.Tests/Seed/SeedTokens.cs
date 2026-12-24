using System.Collections.Concurrent;
using System.Text.Json;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Jeton d'accès et, pour le realm <c>patients</c>, jeton de rafraîchissement qui permet de le renouveler.</summary>
public sealed record IssuedToken(string AccessToken, string? RefreshToken = null);

/// <summary>
/// Renouvelle <b>avant leur expiration</b> les jetons utilisés par le Seed et les parcours (5 minutes dans les realms de développement), sans allonger leur durée
/// ni reprendre une requête refusée. Un jeton suivi (<see cref="Track"/>) peut être gardé aussi longtemps que voulu : chaque émetteur de requêtes demande à
/// <see cref="CurrentAsync"/> la valeur à envoyer. La durée est comptée depuis la réception (<c>exp - iat</c>), sans dépendre de l'horloge de Keycloak.
/// </summary>
public sealed class SeedTokens
{
    /// <summary>Marge avant l'expiration : le délai maximal d'une requête vers la Gateway.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<string, Session> _sessions = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _utcNow;

    /// <summary>Crée un suivi des jetons ; l'horloge est injectable pour les tests unitaires.</summary>
    public SeedTokens(Func<DateTimeOffset>? utcNow = null) => _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);

    /// <summary>Retient un jeton qui vient d'être émis et la façon d'en obtenir un neuf à partir du dernier ; renvoie le jeton d'accès.</summary>
    public string Track(IssuedToken issued, Func<IssuedToken, Task<IssuedToken>> renew)
    {
        var session = new Session(renew) { Latest = issued, RenewAt = RenewAt(issued.AccessToken) };
        _sessions[issued.AccessToken] = session;
        return issued.AccessToken;
    }

    /// <summary>Jeton à envoyer à la place de <paramref name="accessToken"/> : lui-même s'il n'est pas suivi, sinon le dernier de sa session, renouvelé au besoin.</summary>
    public async Task<string> CurrentAsync(string accessToken)
    {
        if (!_sessions.TryGetValue(accessToken, out var session))
            return accessToken;

        if (_utcNow() >= session.RenewAt)
        {
            session.Latest = await session.Renew(session.Latest);
            session.RenewAt = RenewAt(session.Latest.AccessToken);
            _sessions[session.Latest.AccessToken] = session;
        }

        return session.Latest.AccessToken;
    }

    private DateTimeOffset RenewAt(string accessToken)
    {
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        var claims = JsonSerializer.Deserialize<JsonElement>(Convert.FromBase64String(payload));
        var lifetime = TimeSpan.FromSeconds(claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());
        return _utcNow() + lifetime - Margin;
    }

    private sealed class Session(Func<IssuedToken, Task<IssuedToken>> renew)
    {
        public Func<IssuedToken, Task<IssuedToken>> Renew { get; } = renew;
        public required IssuedToken Latest { get; set; }
        public DateTimeOffset RenewAt { get; set; }
    }
}
