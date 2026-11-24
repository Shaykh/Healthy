namespace Healthy.Shared.Application.Cqrs;

/// <summary>
/// Gestionnaire d'une requête (opération de lecture), décoré par le pipeline (journalisation, validation).
/// </summary>
/// <typeparam name="TQuery">Type de la requête.</typeparam>
/// <typeparam name="TResult">Type du résultat : <see cref="Healthy.Shared.Domain.Common.Result"/> ou <c>Result&lt;T&gt;</c> (contrainte D13).</typeparam>
public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : Healthy.Shared.Domain.Common.Result
{
    /// <summary>Traite la requête.</summary>
    /// <param name="query">Requête à traiter.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
