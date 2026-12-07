namespace Healthy.Mobile.Core.Authentication;

/// <summary>Jetons obtenus du serveur d'identité (realm <c>patients</c>) ; secrets, jamais journalisés.</summary>
/// <param name="AccessToken">Jeton d'accès (5 minutes), tenu en mémoire seulement.</param>
/// <param name="RefreshToken">Jeton de rafraîchissement hors ligne, à mémoriser par <see cref="ISecureTokenStore"/>.</param>
public sealed record AuthTokens(string AccessToken, string RefreshToken);

/// <summary>Issue d'une connexion interactive.</summary>
public enum SignInStatus
{
    /// <summary>Connexion réussie.</summary>
    Succeeded,

    /// <summary>L'utilisateur a quitté le navigateur sans terminer.</summary>
    Cancelled,

    /// <summary>Échec (réseau, réponse invalide).</summary>
    Failed,
}

/// <summary>Résultat d'une connexion interactive ; <see cref="Tokens"/> n'est renseigné qu'en cas de succès.</summary>
public sealed record SignInResult(SignInStatus Status, AuthTokens? Tokens = null);

/// <summary>Issue d'un rafraîchissement de jeton.</summary>
public enum RefreshStatus
{
    /// <summary>Nouveaux jetons obtenus.</summary>
    Succeeded,

    /// <summary>Le serveur refuse le jeton (session révoquée ou expirée) : un nouvel OTP est exigé.</summary>
    Refused,

    /// <summary>Serveur injoignable ou erreur transitoire : le jeton est conservé pour un nouvel essai.</summary>
    Unavailable,
}

/// <summary>Résultat d'un rafraîchissement ; <see cref="Tokens"/> n'est renseigné qu'en cas de succès.</summary>
public sealed record RefreshResult(RefreshStatus Status, AuthTokens? Tokens = null);

/// <summary>Connexion OIDC (code d'autorisation avec PKCE) au realm <c>patients</c> ; implémentée par l'application (D12).</summary>
public interface IAuthenticationService
{
    /// <summary>Ouvre le navigateur sur le serveur d'identité : saisie du numéro, puis du code reçu par SMS.</summary>
    Task<SignInResult> SignInAsync(CancellationToken cancellationToken = default);

    /// <summary>Échange le jeton de rafraîchissement contre de nouveaux jetons.</summary>
    Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Révoque le jeton de rafraîchissement auprès du serveur, si possible (sans échec visible).</summary>
    Task SignOutAsync(string? refreshToken, CancellationToken cancellationToken = default);
}
