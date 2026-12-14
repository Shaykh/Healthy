using Healthy.Mobile.Core.Api;

namespace Healthy.Mobile.Core.Patients;

/// <summary>Issue d'un appel d'API sans résultat : succès, ou <see cref="Problem"/> (problem+json, décision sur le code stable).</summary>
public record ApiResult
{
    /// <summary>Problème renvoyé par la plateforme, ou <see langword="null"/> en cas de succès.</summary>
    public ApiProblem? Problem { get; init; }

    /// <summary>Vrai si l'appel a réussi.</summary>
    public bool IsSuccess => Problem is null;

    /// <summary>Succès sans valeur.</summary>
    public static ApiResult Success() => new();

    /// <summary>Échec.</summary>
    public static ApiResult Failure(ApiProblem problem) => new() { Problem = problem };
}

/// <summary>Issue d'un appel d'API avec une valeur.</summary>
/// <typeparam name="T">Type de la valeur.</typeparam>
public sealed record ApiResult<T> : ApiResult
{
    /// <summary>Valeur renvoyée en cas de succès.</summary>
    public T? Value { get; init; }

    /// <summary>Succès avec valeur.</summary>
    public static ApiResult<T> Success(T value) => new() { Value = value };

    /// <summary>Échec.</summary>
    public static new ApiResult<T> Failure(ApiProblem problem) => new() { Problem = problem };
}
