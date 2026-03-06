using System.Collections.Concurrent;

namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Represents the result of an operation that may succeed or fail.
/// </summary>
public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    protected Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
            throw new InvalidOperationException("A successful result cannot have an error.");

        if (!isSuccess && error == Error.None)
            throw new InvalidOperationException("A failed result must have an error.");

        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, Error.None);

    public static Result Failure(Error error) => new(false, error);

    public static Result<T> Success<T>(T value) => new(value, true, Error.None);

    public static Result<T> Failure<T>(Error error) => new(default!, false, error);

    /// <summary>
    /// Creates a failed result for the given response type (Result or Result&lt;T&gt;).
    /// Used when the response type is only known at runtime (e.g. in pipeline behaviors).
    /// </summary>
    /// <param name="responseType">Must be <see cref="Result"/> or <see cref="Result{T}"/>.</param>
    /// <param name="error">The error to wrap.</param>
    /// <returns>A failed result instance (Result or Result&lt;T&gt;) as object.</returns>
    /// <exception cref="InvalidOperationException">Thrown when responseType is not Result or Result&lt;T&gt;.</exception>
    public static object FromError(Type responseType, Error error)
    {
        if (responseType == typeof(Result))
            return Failure(error);

        if (responseType.IsGenericType && responseType.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var valueType = responseType.GetGenericArguments()[0];
            var factory = FailureFactoryCache.GetOrAdd(valueType, t => new Lazy<Func<Error, object>>(() => CreateFailureFactory(t))).Value;
            return factory(error);
        }

        throw new InvalidOperationException(
            $"Result.FromError can only handle Result or Result<T> response types, but got {responseType.Name}.");
    }

    private static Func<Error, object> CreateFailureFactory(Type valueType)
    {
        var failureMethod = typeof(Result)
            .GetMethods()
            .First(m => m.Name == nameof(Failure) &&
                        m.IsGenericMethod &&
                        m.GetParameters().Length == 1 &&
                        m.GetParameters()[0].ParameterType == typeof(Error))
            .MakeGenericMethod(valueType);
        return err => failureMethod.Invoke(null, [err])!;
    }

    private static readonly ConcurrentDictionary<Type, Lazy<Func<Error, object>>> FailureFactoryCache = new();

    public static implicit operator Result(Error error) => Failure(error);
}
