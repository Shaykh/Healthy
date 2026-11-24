using Healthy.Shared.Domain.Common;
using Healthy.Shared.Application.Resilience;

namespace Healthy.Shared.Application.Cqrs.Decorators;

/// <summary>
/// Décorateur de nouvelle tentative applicative (Polly) réservé aux commandes : réessaie sur les échecs transitoires
/// (connexion à la base, délai dépassé), jamais sur un échec de validation ou de règle métier.
/// Les requêtes ne passent pas par ce décorateur.
/// </summary>
/// <typeparam name="TCommand">Type de la commande.</typeparam>
/// <typeparam name="TResult">Type du résultat.</typeparam>
public sealed class RetryCommandHandlerDecorator<TCommand, TResult>(
    ICommandHandler<TCommand, TResult> inner,
    IApplicationRetryPipeline pipeline) : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : Result
{
    /// <inheritdoc />
    public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        return await pipeline.ExecuteAsync(
            async ct => await inner.HandleAsync(command, ct),
            cancellationToken);
    }
}
