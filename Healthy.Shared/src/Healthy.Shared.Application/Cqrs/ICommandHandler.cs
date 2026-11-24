namespace Healthy.Shared.Application.Cqrs;

/// <summary>
/// Gestionnaire d'une commande (opération d'écriture). Il est résolu sous cette forme à deux paramètres de type,
/// décorée par le pipeline (journalisation, validation, nouvelle tentative).
/// </summary>
/// <typeparam name="TCommand">Type de la commande.</typeparam>
/// <typeparam name="TResult">Type du résultat : <see cref="Healthy.Shared.Domain.Common.Result"/> ou <c>Result&lt;T&gt;</c> (contrainte D13).</typeparam>
public interface ICommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : Healthy.Shared.Domain.Common.Result
{
    /// <summary>Traite la commande.</summary>
    /// <param name="command">Commande à traiter.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// Gestionnaire d'une commande sans valeur de retour. Il dérive de <see cref="ICommandHandler{TCommand, TResult}"/>
/// avec <see cref="Healthy.Shared.Domain.Common.Result"/> : seule cette forme à deux paramètres est enregistrée et
/// décorée ; la forme à un paramètre n'est pas résolvable.
/// </summary>
/// <typeparam name="TCommand">Type de la commande.</typeparam>
public interface ICommandHandler<in TCommand> : ICommandHandler<TCommand, Healthy.Shared.Domain.Common.Result>
    where TCommand : ICommand
{
}
