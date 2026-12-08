namespace Healthy.Mobile.Core.Authentication;

/// <summary>Ce que l'application fait au démarrage selon la session mémorisée.</summary>
public enum StartupDecision
{
    /// <summary>Aucune session : connexion par OTP SMS (premier usage ou après déconnexion).</summary>
    SignIn,

    /// <summary>Session de moins de 90 jours : déverrouillage par la biométrie ou le code de l'appareil, sans OTP.</summary>
    Unlock,

    /// <summary>Session de 90 jours ou plus : nouvelle connexion par OTP SMS, avec un message qui l'explique.</summary>
    SessionExpired,
}

/// <summary>Règle de décision connexion, déverrouillage ou OTP (US-002), sans dépendance à MAUI.</summary>
public static class SessionPolicy
{
    /// <summary>Durée de validité glissante du jeton de rafraîchissement hors ligne (90 jours).</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(90);

    /// <summary>
    /// Décide de l'écran de démarrage. Un jeton de moins de 90 jours conduit au déverrouillage ; il peut néanmoins être refusé par le serveur
    /// (session révoquée), ce que <see cref="SessionService.UnlockAsync"/> traite en renvoyant vers l'OTP.
    /// </summary>
    /// <param name="session">Session mémorisée, ou <see langword="null"/>.</param>
    /// <param name="now">Instant courant.</param>
    public static StartupDecision Decide(StoredSession? session, DateTimeOffset now)
    {
        if (session is null || string.IsNullOrWhiteSpace(session.RefreshToken))
        {
            return StartupDecision.SignIn;
        }

        return now - session.IssuedAtUtc >= MaxAge ? StartupDecision.SessionExpired : StartupDecision.Unlock;
    }
}
