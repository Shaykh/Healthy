namespace Healthy.Mobile.Core.Authentication;

/// <summary>
/// Session mémorisée sur l'appareil : le jeton de rafraîchissement hors ligne et la date à laquelle il a été obtenu (connexion ou dernier rafraîchissement).
/// La fenêtre de 90 jours est glissante : chaque rafraîchissement réussi remplace la date (DAT § 4, NFR-014).
/// </summary>
/// <param name="RefreshToken">Jeton de rafraîchissement (<c>offline_access</c>) ; secret, jamais journalisé.</param>
/// <param name="IssuedAtUtc">Date d'obtention du jeton, en UTC.</param>
public sealed record StoredSession(string RefreshToken, DateTimeOffset IssuedAtUtc);
