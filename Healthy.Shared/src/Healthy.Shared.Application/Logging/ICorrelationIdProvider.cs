namespace Healthy.Shared.Application.Logging;

/// <summary>
/// Fournit l'identifiant de corrélation courant lorsqu'il est disponible (par exemple depuis le contexte HTTP).
/// Utilisé par la journalisation de la couche Application pour que chaque entrée de log porte un champ <c>CorrelationId</c> cohérent.
/// </summary>
public interface ICorrelationIdProvider
{
    /// <summary>
    /// Obtient l'identifiant de corrélation de la portée courante, ou <see langword="null"/> s'il n'est pas défini (par exemple hors d'une requête HTTP).
    /// </summary>
    string? GetCorrelationId();
}
