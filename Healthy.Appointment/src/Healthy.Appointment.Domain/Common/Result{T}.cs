namespace Healthy.Appointment.Domain.Common;

/// <summary>
/// Represents the result of an operation that returns a value and may succeed or fail.
/// </summary>
public class Result<T> : Result
{
    private readonly T _value;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access value of a failed result.");

    internal Result(T value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure<T>(error);

    /// <summary>
    /// Maps the result to a new result type if successful.
    /// </summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> func)
    {
        return IsSuccess
            ? Result.Success(func(_value))
            : Result.Failure<TOut>(Error);
    }

    /// <summary>
    /// Binds the result to a new result operation if successful.
    /// </summary>
    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> func)
    {
        return IsSuccess
            ? func(_value)
            : Result.Failure<TOut>(Error);
    }

    /// <summary>
    /// Executes an action if the result is successful.
    /// </summary>
    public Result<T> OnSuccess(Action<T> action)
    {
        if (IsSuccess)
            action(_value);

        return this;
    }

    /// <summary>
    /// Executes an action if the result is a failure.
    /// </summary>
    public Result<T> OnFailure(Action<Error> action)
    {
        if (IsFailure)
            action(Error);

        return this;
    }

    /// <summary>
    /// Executes an action if the result is successful and returns a new result.
    /// </summary>
    public Result<TOut> Then<TOut>(Func<T, Result<TOut>> func)
    {
        return Bind(func);
    }

    /// <summary>
    /// Executes an action if the result is successful and returns the same result.
    /// </summary>
    public Result<T> Then(Action<T> action)
    {
        return OnSuccess(action);
    }
}
