using FluentValidation;
using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Cqrs.Decorators;

/// <summary>
/// Décorateur de validation des commandes par FluentValidation. En cas d'échec, le gestionnaire interne n'est pas
/// appelé et un <see cref="Result"/> (ou <see cref="Result{T}"/>) d'échec de type <c>Validation</c> est renvoyé ;
/// les messages sont joints par « ; ». Sans validateur enregistré, la commande est transmise telle quelle.
/// </summary>
/// <typeparam name="TCommand">Type de la commande.</typeparam>
/// <typeparam name="TResult">Type du résultat (<see cref="Result"/> ou <see cref="Result{T}"/>).</typeparam>
public sealed class ValidationCommandHandlerDecorator<TCommand, TResult>(
    ICommandHandler<TCommand, TResult> inner,
    IEnumerable<IValidator<TCommand>> validators) : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : Result
{
    /// <inheritdoc />
    public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        if (!validators.Any())
        {
            return await inner.HandleAsync(command, cancellationToken);
        }

        var context = new ValidationContext<TCommand>(command);

        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var failures = validationResults
            .Where(r => r.Errors.Count != 0)
            .SelectMany(r => r.Errors)
            .ToList();

        if (failures.Count != 0)
        {
            var combinedMessage = string.Join("; ", failures.Select(f => f.ErrorMessage));
            return (TResult)Result.FromError(typeof(TResult), Error.Validation(combinedMessage));
        }

        return await inner.HandleAsync(command, cancellationToken);
    }
}
