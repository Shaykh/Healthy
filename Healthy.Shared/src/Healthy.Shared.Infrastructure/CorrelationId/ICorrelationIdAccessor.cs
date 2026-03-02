namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Provides access to the current request's correlation ID for logging and tracing.
/// </summary>
public interface ICorrelationIdAccessor
{
    /// <summary>
    /// Gets the correlation ID for the current request, or null if not set (e.g. outside HTTP context).
    /// </summary>
    string? GetCorrelationId();
}
