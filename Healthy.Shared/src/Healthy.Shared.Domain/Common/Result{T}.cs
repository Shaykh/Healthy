namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Résultat d'une opération qui renvoie une valeur et peut réussir ou échouer.
/// </summary>
public class Result<T> : Result
{
    private readonly T _value;

    /// <summary>Obtient la valeur du résultat en succès.</summary>
    /// <exception cref="InvalidOperationException">Levée lorsque le résultat est en échec.</exception>
    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access value of a failed result.");

    internal Result(T value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>Convertit une valeur en résultat en succès.</summary>
    public static implicit operator Result<T>(T value) => Success(value);

    /// <summary>Convertit une erreur en résultat en échec.</summary>
    public static implicit operator Result<T>(Error error) => Failure<T>(error);

    /// <summary>
    /// Transforme la valeur en un résultat d'un autre type si le résultat est un succès.
    /// </summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> func)
    {
        return IsSuccess
            ? Result.Success(func(_value))
            : Result.Failure<TOut>(Error);
    }

    /// <summary>
    /// Enchaîne une autre opération qui renvoie un résultat, si le résultat est un succès.
    /// </summary>
    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> func)
    {
        return IsSuccess
            ? func(_value)
            : Result.Failure<TOut>(Error);
    }

    /// <summary>
    /// Exécute une action si le résultat est un succès.
    /// </summary>
    public Result<T> OnSuccess(Action<T> action)
    {
        if (IsSuccess)
            action(_value);

        return this;
    }

    /// <summary>
    /// Exécute une action si le résultat est un échec.
    /// </summary>
    public Result<T> OnFailure(Action<Error> action)
    {
        if (IsFailure)
            action(Error);

        return this;
    }

    /// <summary>
    /// Alias de <see cref="Bind{TOut}"/> : enchaîne une autre opération qui renvoie un résultat, si le résultat est un succès.
    /// </summary>
    public Result<TOut> Then<TOut>(Func<T, Result<TOut>> func)
    {
        return Bind(func);
    }

    /// <summary>
    /// Alias de <see cref="OnSuccess"/> : exécute l'action si le résultat est un succès, puis renvoie le même résultat.
    /// </summary>
    public Result<T> Then(Action<T> action)
    {
        return OnSuccess(action);
    }
}
