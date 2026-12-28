using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;
using Microsoft.Kiota.Abstractions;

namespace Healthy.Mobile.Core.Api;

/// <summary>Exécution d'un appel du client généré : les erreurs du serveur (problem+json) et du réseau deviennent un <see cref="ApiResult{T}"/>.</summary>
internal static class ApiCalls
{
    /// <summary>Exécute l'appel ; <paramref name="onProblem"/> lit les extensions du problème (créneaux proposés).</summary>
    public static async Task<ApiResult<T>> RunAsync<T>(Func<Task<T>> call, Action<Problem>? onProblem = null)
    {
        try
        {
            return ApiResult<T>.Success(await call());
        }
        catch (Problem problem)
        {
            onProblem?.Invoke(problem);
            return ApiResult<T>.Failure(ApiProblem.From(problem));
        }
        catch (ApiException exception)
        {
            return ApiResult<T>.Failure(new ApiProblem { Status = exception.ResponseStatusCode, Code = ApiProblemReader.GenericCodeFor(exception.ResponseStatusCode) });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<T>.Failure(new ApiProblem { Status = 502, Code = ApiProblemReader.GenericCodeFor(502) });
        }
    }

    /// <summary>Pose l'en-tête <c>Idempotency-Key</c>.</summary>
    public static Action<RequestConfiguration<DefaultQueryParameters>> WithKey(Guid key) =>
        configuration => configuration.Headers.Add("Idempotency-Key", key.ToString());
}
