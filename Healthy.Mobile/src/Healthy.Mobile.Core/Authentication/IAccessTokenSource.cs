namespace Healthy.Mobile.Core.Authentication;

/// <summary>Source du jeton d'accès courant (en mémoire), lu par <see cref="BearerTokenHandler"/>.</summary>
public interface IAccessTokenSource
{
    /// <summary>Jeton d'accès, ou <see langword="null"/> tant que l'utilisateur n'est pas connecté.</summary>
    string? AccessToken { get; }
}
