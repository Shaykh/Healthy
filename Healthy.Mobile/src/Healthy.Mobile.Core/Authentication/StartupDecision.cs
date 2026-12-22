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

/// <summary>
/// Règle de décision connexion, déverrouillage ou OTP (US-002), sans dépendance à MAUI. Mutualisée entre Seneya (fenêtre de 90 jours, jeton hors ligne)
/// et Seneya Pro (session de 12 heures, sans jeton hors ligne, REV-11-004) : seule la durée maximale change (D12).
/// </summary>
public static class SessionPolicy
{
    /// <summary>Durée de validité glissante du jeton de rafraîchissement hors ligne (90 jours).</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(90);

    /// <summary>Durée maximale d'une session de Seneya Pro : les 12 heures de la session du realm <c>professionals</c>, sans jeton hors ligne (REV-11-004).</summary>
    public static readonly TimeSpan ProfessionalMaxAge = TimeSpan.FromHours(12);

    /// <summary>
    /// Décide de l'écran de démarrage. Un jeton de moins de 90 jours conduit au déverrouillage ; il peut néanmoins être refusé par le serveur
    /// (session révoquée), ce que <see cref="SessionService.UnlockAsync"/> traite en renvoyant vers l'OTP.
    /// </summary>
    /// <param name="session">Session mémorisée, ou <see langword="null"/>.</param>
    /// <param name="now">Instant courant.</param>
    public static StartupDecision Decide(StoredSession? session, DateTimeOffset now) => Decide(session, now, MaxAge);

    /// <summary>Décide de l'écran de démarrage pour une durée maximale de session propre à l'application (Seneya Pro : 12 heures).</summary>
    /// <param name="session">Session mémorisée, ou <see langword="null"/>.</param>
    /// <param name="now">Instant courant.</param>
    /// <param name="maxAge">Durée à partir de laquelle la session est expirée.</param>
    public static StartupDecision Decide(StoredSession? session, DateTimeOffset now, TimeSpan maxAge)
    {
        if (session is null || string.IsNullOrWhiteSpace(session.RefreshToken))
        {
            return StartupDecision.SignIn;
        }

        return now - session.IssuedAtUtc >= maxAge ? StartupDecision.SessionExpired : StartupDecision.Unlock;
    }
}
