namespace Healthy.Shared.Application.Resilience;

/// <summary>
/// Application-level retry pipeline for critical operations (e.g. commands).
/// Retries only on transient failures (e.g. DB connection, timeout).
/// </summary>
public interface IApplicationRetryPipeline
{
    /// <summary>
    /// Executes the given async operation with retry on transient failures.
    /// </summary>
    /// <typeparam name="T">Result type.</typeparam>
    /// <param name="action">The operation to execute.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The result of the operation.</returns>
    ValueTask<T> ExecuteAsync<T>(Func<CancellationToken, ValueTask<T>> action, CancellationToken cancellationToken);
}
