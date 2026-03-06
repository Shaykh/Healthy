namespace Healthy.Shared.Application.Logging;

/// <summary>
/// Provides the current correlation ID when available (e.g. from HTTP context).
/// Used by application-layer logging so log entries include a consistent CorrelationId field.
/// </summary>
public interface ICorrelationIdProvider
{
    /// <summary>
    /// Gets the correlation ID for the current scope, or null if not set (e.g. outside HTTP request).
    /// </summary>
    string? GetCorrelationId();
}
