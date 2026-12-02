namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Donne accès à l'identifiant de corrélation de la requête courante, pour la journalisation et le traçage.
/// </summary>
public interface ICorrelationIdAccessor
{
    /// <summary>
    /// Obtient l'identifiant de corrélation de la requête courante, ou <see langword="null"/> s'il n'est pas défini (par exemple hors contexte HTTP).
    /// </summary>
    string? GetCorrelationId();
}
