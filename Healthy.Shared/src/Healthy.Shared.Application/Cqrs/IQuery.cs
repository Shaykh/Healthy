using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Cqrs;

/// <summary>
/// Interface marqueur d'une requête (opération de lecture) qui renvoie <typeparamref name="TResult"/>.
/// </summary>
/// <typeparam name="TResult">Type du résultat : <see cref="Result"/> ou <c>Result&lt;T&gt;</c> (contrainte D13).</typeparam>
public interface IQuery<out TResult>
    where TResult : Result
{
}
