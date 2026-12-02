using System.Collections.Concurrent;

namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Résultat d'une opération qui peut réussir ou échouer.
/// </summary>
public class Result
{
    /// <summary>Indique si l'opération a réussi.</summary>
    public bool IsSuccess { get; }
    /// <summary>Indique si l'opération a échoué.</summary>
    public bool IsFailure => !IsSuccess;
    /// <summary>Obtient l'erreur du résultat ; <c>Error.None</c> en cas de succès.</summary>
    public Error Error { get; }

    /// <summary>Initialise un résultat : un succès ne peut pas porter d'erreur et un échec doit en porter une.</summary>
    /// <exception cref="InvalidOperationException">Levée lorsque cette règle n'est pas respectée.</exception>
    protected Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
            throw new InvalidOperationException("A successful result cannot have an error.");

        if (!isSuccess && error == Error.None)
            throw new InvalidOperationException("A failed result must have an error.");

        IsSuccess = isSuccess;
        Error = error;
    }

    /// <summary>Crée un résultat en succès.</summary>
    public static Result Success() => new(true, Error.None);

    /// <summary>Crée un résultat en échec portant l'erreur donnée.</summary>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>Crée un résultat en succès portant la valeur donnée.</summary>
    public static Result<T> Success<T>(T value) => new(value, true, Error.None);

    /// <summary>Crée un résultat en échec, typé <c>Result&lt;T&gt;</c>, portant l'erreur donnée.</summary>
    public static Result<T> Failure<T>(Error error) => new(default!, false, error);

    /// <summary>
    /// Crée un résultat en échec pour le type de réponse donné (<c>Result</c> ou <c>Result&lt;T&gt;</c>).
    /// À utiliser lorsque le type de réponse n'est connu qu'à l'exécution (par exemple dans les décorateurs du pipeline).
    /// </summary>
    /// <param name="responseType">Doit être <see cref="Result"/> ou <see cref="Result{T}"/>.</param>
    /// <param name="error">Erreur à encapsuler.</param>
    /// <returns>Une instance de résultat en échec (<c>Result</c> ou <c>Result&lt;T&gt;</c>), typée <c>object</c>.</returns>
    /// <exception cref="InvalidOperationException">Levée lorsque <paramref name="responseType"/> n'est ni <c>Result</c> ni <c>Result&lt;T&gt;</c>.</exception>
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

    /// <summary>Convertit une erreur en résultat en échec.</summary>
    public static implicit operator Result(Error error) => Failure(error);
}
