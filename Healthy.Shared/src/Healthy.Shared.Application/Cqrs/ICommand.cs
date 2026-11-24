using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Cqrs;

/// <summary>
/// Interface marqueur d'une commande (opération d'écriture) qui renvoie <typeparamref name="TResult"/>.
/// </summary>
/// <typeparam name="TResult">Type du résultat : <see cref="Result"/> ou <see cref="Result{T}"/> (contrainte D13).</typeparam>
public interface ICommand<out TResult>
    where TResult : Result
{
}

/// <summary>
/// Interface marqueur d'une commande sans valeur de retour : son résultat est un <see cref="Result"/>.
/// </summary>
public interface ICommand : ICommand<Result>
{
}
