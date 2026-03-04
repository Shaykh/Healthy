namespace Healthy.Shared.Infrastructure.Resilience;

/// <summary>
/// Configuration for application-level retry (critical commands).
/// </summary>
public sealed class ApplicationRetryOptions
{
    public const string SectionName = "ApplicationRetry";

    /// <summary>
    /// Maximum number of retry attempts (excluding the first try). Default: 3.
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Initial delay in milliseconds before the first retry. Exponential backoff with jitter is applied. Default: 500.
    /// </summary>
    public int InitialDelayMs { get; set; } = 500;
}
