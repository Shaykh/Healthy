namespace Healthy.Mobile.Core.Authentication;

/// <summary>Source du jeton d'accès courant (en mémoire), lue et rafraîchie par <see cref="BearerTokenHandler"/> (REV-11-008).</summary>
public interface IAccessTokenSource
{
    /// <summary>Jeton d'accès, ou <see langword="null"/> tant que l'utilisateur n'est pas connecté.</summary>
    string? AccessToken { get; }

    /// <summary>Date d'expiration du jeton d'accès (claim <c>exp</c>), ou <see langword="null"/> si elle est inconnue.</summary>
    DateTimeOffset? AccessTokenExpiresAt { get; }

    /// <summary>
    /// Obtient un nouveau jeton d'accès par le jeton de rafraîchissement. Si le jeton courant n'est plus <paramref name="staleAccessToken"/>
    /// (un autre appel l'a déjà remplacé), le rafraîchissement n'est pas rejoué.
    /// </summary>
    /// <param name="staleAccessToken">Jeton refusé ou expiré, tel que l'appelant l'a lu.</param>
    /// <param name="cancellationToken">Annulation.</param>
    /// <returns>Vrai si un jeton d'accès valable est disponible ; faux si la session est refusée ou le serveur injoignable.</returns>
    Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default);
}
