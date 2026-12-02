namespace Healthy.Shared.Application.Resilience;

/// <summary>
/// Pipeline de nouvelle tentative applicative pour les opérations critiques (par exemple les commandes).
/// Ne réessaie que sur les échecs transitoires (par exemple connexion à la base, délai dépassé).
/// </summary>
public interface IApplicationRetryPipeline
{
    /// <summary>
    /// Exécute l'opération asynchrone donnée, avec de nouvelles tentatives sur les échecs transitoires.
    /// </summary>
    /// <typeparam name="T">Type du résultat.</typeparam>
    /// <param name="action">Opération à exécuter.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Le résultat de l'opération.</returns>
    ValueTask<T> ExecuteAsync<T>(Func<CancellationToken, ValueTask<T>> action, CancellationToken cancellationToken);
}
